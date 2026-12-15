#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Utility;
#else
using Assets.Scripts.Utility;
#endif
using UnityEngine;
using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using Bonkipelago.UI;

namespace Bonkipelago
{
    internal partial class Network
    {
        public static DeathLinkService deathLinkService;
        public static int deathLinkThreshold = 0;
        public static string deathLinkMessage = "{player} is ded, maybe him skill issue?";
        public static bool deathLinkResetOnReceive = true;
        public static bool deathLinkForcedDeath = false;
        private static int _deathCount = 0;
        private static bool _suppressNextSend;
        private static bool _deathHandled;
        private static bool _pendingDeathLink;
        private static float _deathLinkIgnoreUntil;
        private const float DeathLinkIgnoreSeconds = 5f;

        public static void OnRunStarted()
        {
            _deathHandled = false;
            _pendingDeathLink = false;
        }

        private static void ResetDeathLinkRuntime()
        {
            _deathCount = 0;
            _suppressNextSend = false;
            _deathHandled = false;
            _deathLinkIgnoreUntil = 0f;
        }

        private static void ReceiveDeathLink(DeathLink deathLink)
        {
            if (Time.unscaledTime < _deathLinkIgnoreUntil) return;
            if (!IsInRun()) return;

            var cause = string.IsNullOrEmpty(deathLink.Cause) ? deathLink.Source + " died" : deathLink.Cause;
            Log.Msg("Death link received: " + cause);
            LogWindow.AppendLine($"<color=red>{cause}</color>");
            if (deathLinkResetOnReceive)
                _deathCount = 0;
            _pendingDeathLink = true;
        }

        public static void TickDeathLink()
        {
            if (!_pendingDeathLink) return;
            if (!IsInRun())
            {
                _pendingDeathLink = false;
                return;
            }
            if (MyTime.paused || Time.timeScale <= 0f) return;

            _pendingDeathLink = false;
            KillFromDeathLink();
        }

        private static void KillFromDeathLink()
        {
            _deathLinkIgnoreUntil = Time.unscaledTime + DeathLinkIgnoreSeconds;
            _suppressNextSend = true;
            GameManager.Instance.OnDied();
        }

        private static bool IsInRun()
        {
            var game = GameManager.Instance;
            return game != null && game.IsPlaying() && !game.isGameOver;
        }

        public static void SendDeathLink()
        {
            if (_suppressNextSend)
            {
                _suppressNextSend = false;
                _deathHandled = true;
                return;
            }
            if (_deathHandled || Time.unscaledTime < _deathLinkIgnoreUntil) return;
            if (deathLinkService == null) return;
            var gameManager = GameManager.Instance;
            if (gameManager == null || !gameManager.IsPlaying()) return;
            if (!deathLinkForcedDeath && gameManager.IsFinalSwarm()) return;

            _deathHandled = true;
            _deathCount++;
            Log.Msg($"Death count: {_deathCount}/{deathLinkThreshold}");
            if (_deathCount < deathLinkThreshold) return;

            _deathCount = 0;
            _deathLinkIgnoreUntil = Time.unscaledTime + DeathLinkIgnoreSeconds;
            var message = deathLinkMessage.Replace("{player}", playerName);
            deathLinkService.SendDeathLink(new DeathLink(playerName, message));
            LogWindow.AppendLine($"<color=red>{message}</color>");
            Log.Msg($"Sent death link: {message}");
        }
    }
}