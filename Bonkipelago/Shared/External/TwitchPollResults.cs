using System;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Bonkipelago
{
    internal static class TwitchPollResults
    {
        internal static string[] ChoiceIds(string[] titles, JArray choices)
        {
            if (choices == null || choices.Count != titles.Length)
                throw new Exception("Twitch did not return the expected poll choices");
            var ids = new string[titles.Length];
            for (var i = 0; i < titles.Length; i++)
            {
                var matches = choices.Where(entry => (string)entry["title"] == titles[i]).ToArray();
                if (matches.Length != 1 || string.IsNullOrEmpty((string)matches[0]["id"]))
                    throw new Exception("Twitch returned an unrecognized poll choice");
                ids[i] = (string)matches[0]["id"];
            }
            if (ids.Distinct().Count() != ids.Length)
                throw new Exception("Twitch returned duplicate poll choice IDs");
            return ids;
        }

        internal static int[] Votes(string[] ids, JArray choices)
        {
            if (choices == null || choices.Count != ids.Length)
                throw new Exception("Twitch did not return the expected poll results");
            var votes = new int[ids.Length];
            for (var i = 0; i < ids.Length; i++)
            {
                var matches = choices.Where(entry => (string)entry["id"] == ids[i]).ToArray();
                if (matches.Length != 1 || matches[0]["votes"]?.Type != JTokenType.Integer)
                    throw new Exception("Twitch returned invalid poll results");
                votes[i] = (int)matches[0]["votes"];
                if (votes[i] < 0) throw new Exception("Twitch returned an invalid vote count");
            }
            return votes;
        }
    }
}
