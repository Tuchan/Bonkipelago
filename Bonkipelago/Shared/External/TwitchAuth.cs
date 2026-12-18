using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Bonkipelago
{
    internal static class TwitchAuth
    {
        internal sealed class Settings
        {
            public bool Enabled { get; set; }
            public string ClientId { get; set; } = "ejqrlhnz0dlylbrmko1ak5f8skqp0l";
            public string AccessToken { get; set; }
            public string RefreshToken { get; set; }
            public string Channel { get; set; }
            public bool ChatVoting { get; set; } = true;
            public int IntervalSeconds { get; set; } = 300;
            public int PollSeconds { get; set; } = 60;
        }

        static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        static string PathName => Path.Combine(Loader.ModDirectory, "Saves", "twitch.json");
        static int _generation;
        static DateTime _nextValidation;
        static string _verificationUrl;

        internal static Settings Current { get; private set; } = new();
        internal static string Status { get; private set; } = "Not connected";
        internal static bool Ready { get; private set; }
        internal static bool ChatAllowed { get; private set; }
        internal static bool PollsAllowed { get; private set; }
        internal static string UserId { get; private set; }
        internal static bool Busy { get; private set; }

        internal static void Initialize()
        {
            try
            {
                if (File.Exists(PathName)) Current = JsonConvert.DeserializeObject<Settings>(File.ReadAllText(PathName)) ?? new Settings();
                if (string.IsNullOrWhiteSpace(Current.ClientId)) Current.ClientId = new Settings().ClientId;
                Current.IntervalSeconds = Math.Max(30, Current.IntervalSeconds);
                Current.PollSeconds = Math.Clamp(Current.PollSeconds, 15, 1800);
                if (string.IsNullOrWhiteSpace(Current.AccessToken) || string.IsNullOrWhiteSpace(Current.RefreshToken))
                {
                    if (Current.AccessToken != null || Current.RefreshToken != null || Current.Channel != null)
                        Disconnect();
                    return;
                }
                Status = "Checking Twitch connection...";
            }
            catch (Exception e) { Log.Warning("Twitch settings: " + e.Message); Current = new Settings(); }
        }

        internal static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PathName));
                var temporary = PathName + ".tmp";
                File.WriteAllText(temporary, JsonConvert.SerializeObject(Current, Formatting.Indented));
                File.Move(temporary, PathName, true);
            }
            catch (Exception e) { Log.Warning("Could not save Twitch settings: " + e.Message); }
        }

        internal static void SetEnabled(bool value) { Current.Enabled = value; Save(); }
        internal static void SetVotingMode(bool chat) { Current.ChatVoting = chat || !PollsAllowed; Save(); }
        internal static void SetInterval(int seconds) { Current.IntervalSeconds = Math.Max(30, seconds); Save(); }
        internal static void SetPollDuration(int seconds) { Current.PollSeconds = Math.Clamp(seconds, 15, 1800); Save(); }

        internal static void Tick()
        {
            if (Busy || string.IsNullOrEmpty(Current.AccessToken) || DateTime.UtcNow < _nextValidation) return;
            Busy = true;
            _nextValidation = DateTime.UtcNow.AddMinutes(1);
            _ = Validate(_generation, Current.AccessToken);
        }

        static async Task<JObject> Post(string url, Dictionary<string, string> fields)
        {
            using var response = await Client.PostAsync(url, new FormUrlEncodedContent(fields));
            var json = JObject.Parse(await response.Content.ReadAsStringAsync());
            if (!response.IsSuccessStatusCode) throw new AuthError(response.StatusCode, (string)json["message"] ?? "Twitch request failed");
            return json;
        }

        sealed class AuthError : Exception
        {
            internal HttpStatusCode Code;
            internal AuthError(HttpStatusCode code, string message) : base(message) { Code = code; }
        }

        internal static void Connect()
        {
            if (_verificationUrl != null)
            {
                Application.OpenURL(_verificationUrl);
                return;
            }
            if (Busy) return;
            Busy = true;
            Status = "Preparing Twitch authorization...";
            var generation = ++_generation;
            _ = BeginAuthorization(generation);
        }

        static async Task BeginAuthorization(int generation)
        {
            try
            {
                var device = await Post("https://id.twitch.tv/oauth2/device", new() { ["client_id"] = Current.ClientId, ["scopes"] = "channel:manage:polls user:read:chat user:write:chat" });
                var deviceCode = (string)device["device_code"];
                var verification = (string)device["verification_uri"];
                var userCode = (string)device["user_code"];
                var interval = Math.Max(5, (int?)device["interval"] ?? 5);
                var expires = DateTime.UtcNow.AddSeconds((int?)device["expires_in"] ?? 1800);
                if (string.IsNullOrEmpty(deviceCode) || string.IsNullOrEmpty(userCode) || !Uri.TryCreate(verification, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "www.twitch.tv")
                    throw new Exception("Invalid Twitch authorization response");
                Utils.RunLater(() =>
                {
                    if (generation != _generation) return;
                    _verificationUrl = verification;
                    Status = "A Twitch page opened in your browser. Authorize there. Code: " + userCode;
                    Application.OpenURL(verification);
                });
                while (DateTime.UtcNow < expires)
                {
                    await Task.Delay(TimeSpan.FromSeconds(interval));
                    if (generation != _generation) return;
                    try
                    {
                        var token = await Post("https://id.twitch.tv/oauth2/token", new() { ["client_id"] = Current.ClientId, ["device_code"] = deviceCode, ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code" });
                        var access = (string)token["access_token"];
                        var refresh = (string)token["refresh_token"];
                        if (string.IsNullOrEmpty(access) || string.IsNullOrEmpty(refresh)) throw new Exception("Twitch did not provide tokens");
                        Utils.RunLater(() =>
                        {
                            if (generation != _generation) return;
                            _verificationUrl = null;
                            Current.AccessToken = access;
                            Current.RefreshToken = refresh;
                            Ready = false;
                            Status = "Checking Twitch connection...";
                            Busy = false;
                            _nextValidation = DateTime.MinValue;
                            Save();
                        });
                        return;
                    }
                    catch (AuthError e) when (e.Message == "authorization_pending") { }
                    catch (AuthError e) when (e.Message == "slow_down") { interval += 5; }
                }
                throw new Exception("Twitch authorization expired");
            }
            catch (Exception e) { SetFailure(generation, "Twitch connection: " + e.Message); }
        }

        static async Task Validate(int generation, string token)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, "https://id.twitch.tv/oauth2/validate");
                request.Headers.Authorization = new AuthenticationHeaderValue("OAuth", token);
                using var response = await Client.SendAsync(request);
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    await Refresh(generation);
                    return;
                }
                if (!response.IsSuccessStatusCode) throw new Exception("Twitch validation returned HTTP " + (int)response.StatusCode);
                var data = JObject.Parse(await response.Content.ReadAsStringAsync());
                if ((string)data["client_id"] != Current.ClientId || !(data["scopes"] is JArray scopes) || !scopes.Any(scope => (string)scope == "channel:manage:polls"))
                    throw new AuthError(HttpStatusCode.Unauthorized, "Poll permission missing; connect Twitch again");
                var canChat = scopes.Any(scope => (string)scope == "user:read:chat") && scopes.Any(scope => (string)scope == "user:write:chat");
                using var userRequest = new HttpRequestMessage(HttpMethod.Get, "https://api.twitch.tv/helix/users");
                userRequest.Headers.Add("Client-Id", Current.ClientId);
                userRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                using var userResponse = await Client.SendAsync(userRequest);
                userResponse.EnsureSuccessStatusCode();
                var user = JObject.Parse(await userResponse.Content.ReadAsStringAsync())["data"]?[0];
                var userId = (string)user?["id"];
                var broadcasterType = (string)user?["broadcaster_type"];
                if (string.IsNullOrEmpty(userId)) throw new Exception("Twitch channel not found");
                var remaining = (int?)data["expires_in"] ?? 0;
                if (remaining <= 300) { await Refresh(generation); return; }
                Utils.RunLater(() =>
                {
                    if (generation != _generation) return;
                    Current.Channel = (string)data["login"];
                    UserId = userId;
                    ChatAllowed = canChat;
                    PollsAllowed = broadcasterType == "affiliate" || broadcasterType == "partner";
                    if (!PollsAllowed && !Current.ChatVoting) Current.ChatVoting = true;
                    Ready = true;
                    Busy = false;
                    Status = "Connected: " + Current.Channel;
                    _nextValidation = DateTime.UtcNow.AddSeconds(Math.Min(3600, Math.Max(30, remaining - 300)));
                    Save();
                });
            }
            catch (Exception e) { SetFailure(generation, e.Message, e is AuthError); }
        }

        static async Task Refresh(int generation)
        {
            var data = await Post("https://id.twitch.tv/oauth2/token", new() { ["client_id"] = Current.ClientId, ["refresh_token"] = Current.RefreshToken, ["grant_type"] = "refresh_token" });
            var access = (string)data["access_token"];
            var refresh = (string)data["refresh_token"];
            if (string.IsNullOrEmpty(access) || string.IsNullOrEmpty(refresh)) throw new Exception("Twitch did not provide refreshed tokens");
            Utils.RunLater(() =>
            {
                if (generation != _generation) return;
                Current.AccessToken = access;
                Current.RefreshToken = refresh;
                Ready = false;
                Busy = false;
                _nextValidation = DateTime.MinValue;
                Save();
            });
        }

        static void SetFailure(int generation, string message, bool authorization = false)
        {
            Utils.RunLater(() =>
            {
                if (generation != _generation) return;
                Busy = false;
                _verificationUrl = null;
                Ready = false;
                Status = authorization ? "Reconnect Twitch: " + message : message;
                _nextValidation = DateTime.UtcNow.AddMinutes(1);
                Log.Warning("Twitch: " + message);
            });
        }

        internal static void Disconnect()
        {
            _generation++;
            _verificationUrl = null;
            Busy = false;
            Ready = false;
            ChatAllowed = false;
            PollsAllowed = false;
            UserId = null;
            Current.AccessToken = null;
            Current.RefreshToken = null;
            Current.Channel = null;
            Status = "Not connected";
            Save();
        }

        internal static bool IsAwaitingAuthorization()
        {
            return _verificationUrl != null;
        }
    }
}