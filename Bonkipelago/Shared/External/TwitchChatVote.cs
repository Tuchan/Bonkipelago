using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Bonkipelago
{
    internal static class TwitchChatVote
    {
        static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        static CancellationTokenSource _stop;
        static int _generation;
        static double _deadline;
        static readonly Dictionary<string, int> Votes = new();
        static readonly HashSet<string> Messages = new();
        internal static bool Connected { get; private set; }
        internal static bool Voting { get; private set; }
        internal static double SecondsRemaining => _deadline - Time.unscaledTimeAsDouble;
        internal static string Status { get; private set; } = "";

        internal static void Start()
        {
            if (_stop != null) return;
            if (!TwitchAuth.ChatAllowed)
            {
                Status = "Reconnect Twitch to grant chat permissions.";
                return;
            }
            _stop = new CancellationTokenSource();
            var generation = ++_generation;
            var token = TwitchAuth.Current.AccessToken;
            var client = TwitchAuth.Current.ClientId;
            var user = TwitchAuth.UserId;
            _ = Listen(generation, token, client, user, _stop.Token);
        }

        internal static void Stop()
        {
            if (_stop == null) return;
            _generation++;
            _stop?.Cancel();
            _stop?.Dispose();
            _stop = null;
            Connected = false;
            Voting = false;
            Votes.Clear();
            Messages.Clear();
            Status = "";
        }

        static async Task<JObject> Post(string path, object body, string token, string client)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.twitch.tv/helix/" + path);
            request.Headers.Add("Client-Id", client);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
            using var response = await Client.SendAsync(request);
            if (!response.IsSuccessStatusCode) throw new Exception("Twitch returned HTTP " + (int)response.StatusCode);
            return JObject.Parse(await response.Content.ReadAsStringAsync());
        }

        static async Task Listen(int generation, string token, string client, string user, CancellationToken stop)
        {
            string url = "wss://eventsub.wss.twitch.tv/ws";
            bool reconnect = false;
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    using var socket = new ClientWebSocket();
                    await socket.ConnectAsync(new Uri(url), stop);
                    var buffer = new byte[16384];
                    while (!stop.IsCancellationRequested)
                    {
                        using var stream = new System.IO.MemoryStream();
                        WebSocketReceiveResult result;
                        do
                        {
                            result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), stop);
                            if (result.MessageType == WebSocketMessageType.Close) throw new Exception("Chat connection closed");
                            stream.Write(buffer, 0, result.Count);
                            if (stream.Length > 262144) throw new Exception("Chat message too large");
                        } while (!result.EndOfMessage);
                        var packet = JObject.Parse(Encoding.UTF8.GetString(stream.ToArray()));
                        var kind = (string)packet["metadata"]?["message_type"];
                        if (kind == "session_welcome")
                        {
                            if (!reconnect)
                                await Post("eventsub/subscriptions", new { type = "channel.chat.message", version = "1", condition = new { broadcaster_user_id = user, user_id = user }, transport = new { method = "websocket", session_id = (string)packet["payload"]?["session"]?["id"] } }, token, client);
                            reconnect = false;
                            Utils.RunLater(() => { if (generation == _generation) { Connected = true; Status = ""; } });
                        }
                        else if (kind == "session_reconnect")
                        {
                            var next = (string)packet["payload"]?["session"]?["reconnect_url"];
                            if (!Uri.TryCreate(next, UriKind.Absolute, out var address) || address.Scheme != "wss" || address.Host != "eventsub.wss.twitch.tv") throw new Exception("Invalid chat reconnect URL");
                            url = next;
                            reconnect = true;
                            break;
                        }
                        else if (kind == "notification")
                        {
                            var evt = packet["payload"]?["event"];
                            var chatter = (string)evt?["chatter_user_id"];
                            var message = ((string)evt?["message"]?["text"])?.Trim();
                            var messageId = (string)packet["metadata"]?["message_id"];
                            Utils.RunLater(() =>
                            {
                                if (generation != _generation || !Voting || SecondsRemaining <= 0
                                    || string.IsNullOrEmpty(chatter) || string.IsNullOrEmpty(messageId) || !Messages.Add(messageId)) return;
                                if (message == "1" || message == "2" || message == "3") Votes[chatter] = int.Parse(message) - 1;
                            });
                        }
                        else if (kind == "revocation") throw new Exception("Twitch revoked chat access");
                    }
                }
                catch (OperationCanceledException) { return; }
                catch (Exception e)
                {
                    reconnect = false;
                    url = "wss://eventsub.wss.twitch.tv/ws";
                    Utils.RunLater(() => { if (generation == _generation) { Connected = false; Voting = false; Status = "Chat connection: " + e.Message; } });
                    try { await Task.Delay(TimeSpan.FromSeconds(10), stop); } catch (OperationCanceledException) { return; }
                }
            }
        }

        internal static async Task Announce(string message)
        {
            var user = TwitchAuth.UserId;
            var response = await Post("chat/messages", new { broadcaster_id = user, sender_id = user, message }, TwitchAuth.Current.AccessToken, TwitchAuth.Current.ClientId);
            if ((bool?)response["data"]?[0]?["is_sent"] != true) throw new Exception("Twitch did not send the chat message");
        }

        internal static void Begin(double deadline)
        {
            Votes.Clear();
            Messages.Clear();
            _deadline = deadline;
            Voting = true;
        }

        internal static int[] Counts()
        {
            var counts = new int[3];
            foreach (var vote in Votes.Values) counts[vote]++;
            return counts;
        }

        internal static int[] Finish()
        {
            Voting = false;
            var counts = Counts();
            Votes.Clear();
            Messages.Clear();
            return counts;
        }
    }
}
