#if MELONLOADER
using Il2CppAssets.Scripts.Utility;
#else
using Assets.Scripts.Utility;
#endif
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Bonkipelago.UI;
using UnityEngine;
using Random = System.Random;

namespace Bonkipelago
{
    internal static class TwitchPolls
    {
        static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        static readonly Random Random = new Random();
        static readonly Queue<(Action Apply, double DeliverAt)> PendingVotes = new();
        static bool _busy;
        static bool _wasPlaying;
        static bool _chatMode;
        static int _run;
        static float _lastRoundRequestAt;
        static double _retryRoundAt;
        static DateTime _nextPollCheckAt;
        static DateTime _pollDeadline;
        static int[] _pollVotes;
        static string _broadcaster;
        static string _poll;
        static List<CrowdChoice> _choices;
        internal static string Status { get; private set; } = "";

        internal static void Stop()
        {
            _wasPlaying = false;
            TwitchChatVote.Stop();
            ResetRound();
        }

        static void ResetRound()
        {
            _run++;
            _poll = null;
            _choices = null;
            _pollVotes = null;
            PendingVotes.Clear();
            _lastRoundRequestAt = MyTime.time;
            _retryRoundAt = 0;
            ChatVoteOverlay.Hide();
        }

        internal static void Tick()
        {
            var playing = CanVote();
            var chat = !IsTwitchPollMode();
            if (playing && chat) TwitchChatVote.Start();
            else TwitchChatVote.Stop();
            if (playing != _wasPlaying || chat != _chatMode)
            {
                _wasPlaying = playing;
                _chatMode = chat;
                ResetRound();
            }
            if (_poll == "chat")
            {
                if (TwitchChatVote.Voting)
                    ChatVoteOverlay.UpdateVote(TwitchChatVote.Counts(), (float)TwitchChatVote.SecondsRemaining);
                else
                    ChatVoteOverlay.Hide();
            }
            else if (_poll != null)
                ChatVoteOverlay.UpdateVote(_pollVotes, PollSecondsRemaining());
            ChatVoteOverlay.Tick();

            if (!playing) return;
            DeliverPendingVote();
            if (_busy) return;
            if (_poll != null && !chat)
            {
                if (DateTime.UtcNow < _nextPollCheckAt) return;
                _busy = true;
                _ = CheckPoll(_poll, _choices, _run);
                return;
            }
            if (_poll == "chat")
            {
                if (TwitchChatVote.SecondsRemaining > 0) return;
                FinishVote(TwitchChatVote.Finish(), true);
            }

            if (ChatVoteOverlay.Visible) return;
            var now = MyTime.time;
            if (now < _lastRoundRequestAt + TwitchAuth.Current.IntervalSeconds || Time.unscaledTimeAsDouble < _retryRoundAt
                || (chat && !TwitchChatVote.Connected) || !Rewards.CanDeliverVote()) return;

            _lastRoundRequestAt = now;
            List<CrowdChoice> choices;
            try { choices = CrowdVotes.CreateChoices(); }
            catch (Exception e)
            {
                Log.Error("Could not build crowd vote: " + e);
                return;
            }
            _busy = true;
            if (chat) _ = StartChatVote(choices, _run);
            else _ = StartPoll(choices, _run);
        }

        internal static void ScheduleReward(Action apply, double delay = 0)
        {
            PendingVotes.Enqueue((apply, Time.unscaledTimeAsDouble + delay));
        }

        static void DeliverPendingVote()
        {
            if (PendingVotes.Count == 0 || Time.unscaledTimeAsDouble < PendingVotes.Peek().DeliverAt || !Rewards.CanDeliverVote())
                return;
            var pending = PendingVotes.Dequeue();
            try { pending.Apply(); }
            catch (Exception e) { Log.Error("Crowd vote delivery failed: " + e); }
        }

        static void FinishVote(int[] votes, bool completed)
        {
            var chat = _poll == "chat";
            var choices = _choices;
            _poll = null;
            _choices = null;
            _pollVotes = null;
            if (!completed)
            {
                ChatVoteOverlay.Hide();
                return;
            }

            var max = votes.Max();
            var leaders = Enumerable.Range(0, votes.Length).Where(i => max > 0 && votes[i] == max).ToArray();
            var selected = leaders.Length == 0 ? -1 : leaders[Random.Next(leaders.Length)];
            var isTrap = selected >= 0 && choices[selected].IsTrap;
            ChatVoteOverlay.ShowResult(votes, leaders, selected, isTrap, index =>
            {
                var winner = index < 0 ? null : choices[index];
                if (winner != null) ScheduleReward(winner.Apply, 2);
                if (!chat && winner != null) Log.Msg("Twitch chose " + winner.Title);
            });
        }

        static string ChatAnnouncement(List<CrowdChoice> choices, int duration)
        {
            string Format(bool compact)
            {
                var options = choices.Select((choice, index) => $"[{index + 1}]\u00A0{(compact ? choice.PollTitle : choice.Title)}");
                return $"({duration}s) Type a number to vote! • " + string.Join(" • ", options);
            }

            var message = Format(false);
            return message.Length <= 500 ? message : Format(true);
        }

        static async Task StartChatVote(List<CrowdChoice> choices, int run)
        {
            try
            {
                var duration = TwitchAuth.Current.PollSeconds;
                await TwitchChatVote.Announce(ChatAnnouncement(choices, duration));
                Utils.RunLater(() =>
                {
                    _busy = false;
                    if (run != _run || !CanVote() || !TwitchChatVote.Connected
                        || IsTwitchPollMode()) return;
                    _choices = choices;
                    _poll = "chat";
                    TwitchChatVote.Begin(Time.unscaledTimeAsDouble + duration);
                    ChatVoteOverlay.Show(choices.Select(choice => choice.DisplayTitle).ToArray(), duration);
                    Status = "";
                    Log.Msg("Twitch chat vote started");
                });
            }
            catch (Exception e) { Failed(e, run); }
        }

        static async Task<JObject> Request(HttpMethod method, string path, object body = null)
        {
            using var request = new HttpRequestMessage(method, "https://api.twitch.tv/helix/" + path);
            request.Headers.Add("Client-Id", TwitchAuth.Current.ClientId);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TwitchAuth.Current.AccessToken);
            if (body != null) request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
            using var response = await Client.SendAsync(request);
            var text = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                if (method == HttpMethod.Post && path == "polls" && response.StatusCode == System.Net.HttpStatusCode.Forbidden)
                    throw new PollUnavailableException();
                throw new Exception("Twitch returned HTTP " + (int)response.StatusCode);
            }
            return JObject.Parse(text);
        }

        sealed class PollUnavailableException : Exception
        {
            public PollUnavailableException() : base("Twitch polls require an Affiliate or Partner channel.") { }
        }

        static void SchedulePollCheck(DateTime now)
        {
            var refreshAt = now.AddSeconds(5);
            _nextPollCheckAt = _pollDeadline > now && _pollDeadline < refreshAt ? _pollDeadline : refreshAt;
        }

        static async Task StartPoll(List<CrowdChoice> choices, int run)
        {
            try
            {
                var broadcaster = TwitchAuth.UserId;
                if (string.IsNullOrEmpty(broadcaster)) throw new Exception("No broadcaster found for token");
                var duration = TwitchAuth.Current.PollSeconds;
                var titles = choices.Select(choice => choice.PollTitle).ToArray();
                var result = await Request(HttpMethod.Post, "polls", new
                {
                    broadcaster_id = broadcaster,
                    title = "Choose What Happens Next",
                    choices = titles.Select(title => new { title }).ToArray(),
                    duration
                });
                var data = result["data"]?[0];
                var poll = (string)data?["id"];
                if (string.IsNullOrEmpty(poll)) throw new Exception("Twitch did not return a poll ID");
                var ids = TwitchPollResults.ChoiceIds(titles, data?["choices"] as JArray);
                for (var i = 0; i < choices.Count; i++) choices[i].TwitchId = ids[i];
                var started = (DateTimeOffset?)data?["started_at"]
                    ?? throw new Exception("Twitch did not return the poll start time");
                var deadline = started.UtcDateTime.AddSeconds(duration);
                Utils.RunLater(() =>
                {
                    _busy = false;
                    if (run != _run || !CanVote() || !IsTwitchPollMode()) return;
                    Status = "";
                    _broadcaster = broadcaster;
                    _poll = poll;
                    _choices = choices;
                    _pollDeadline = deadline;
                    _pollVotes = new int[choices.Count];
                    var now = DateTime.UtcNow;
                    if (deadline <= now)
                        _nextPollCheckAt = now;
                    else
                        SchedulePollCheck(now);
                    ChatVoteOverlay.Show(choices.Select(choice => choice.DisplayTitle).ToArray(), PollSecondsRemaining(), true);
                    Log.Msg("Twitch poll started");
                });
            }
            catch (Exception e) { Failed(e, run); }
        }

        static async Task CheckPoll(string poll, List<CrowdChoice> choices, int run)
        {
            try
            {
                var result = await Request(HttpMethod.Get, "polls?broadcaster_id=" + Uri.EscapeDataString(_broadcaster) + "&id=" + Uri.EscapeDataString(poll));
                var data = result["data"]?[0];
                var status = (string)data?["status"];
                var results = data?["choices"] as JArray;
                if (status == null || results == null)
                    throw new Exception("Twitch did not return poll results");
                var votes = TwitchPollResults.Votes(choices.Select(choice => choice.TwitchId).ToArray(), results);
                Utils.RunLater(() =>
                {
                    _busy = false;
                    if (run != _run || !CanVote() || !IsTwitchPollMode()) return;
                    if (status == "ACTIVE")
                    {
                        _pollVotes = votes;
                        SchedulePollCheck(DateTime.UtcNow);
                        return;
                    }
                    FinishVote(votes, status == "COMPLETED");
                });
            }
            catch (Exception e) { Failed(e, run); }
        }

        static void Failed(Exception error, int run)
        {
            Utils.RunLater(() =>
            {
                _busy = false;
                if (run != _run) return;
                Status = error is PollUnavailableException ? error.Message : "Poll error: " + error.Message;
                if (_poll != null && !_chatMode)
                    _nextPollCheckAt = DateTime.UtcNow.AddSeconds(30);
                else
                    _retryRoundAt = Time.unscaledTimeAsDouble + (error is PollUnavailableException ? 300 : 30);
                Log.Warning("Twitch poll: " + error.Message);
            });
        }

        static bool CanVote()
        {
            return RoomRules.CanUseCrowdControl() && TwitchAuth.Current.Enabled && TwitchAuth.Ready && Rewards.IsInRun();
        }

        static bool IsTwitchPollMode()
        {
            return !TwitchAuth.Current.ChatVoting && TwitchAuth.PollsAllowed;
        }

        static float PollSecondsRemaining()
        {
            return (float)(_pollDeadline - DateTime.UtcNow).TotalSeconds;
        }
    }
}