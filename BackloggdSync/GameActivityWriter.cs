using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Playnite.SDK.Models;

namespace BackloggdSync
{
    internal static class GameActivityWriter
    {
        public const string GameActivityId = "afbb1a0d-04a1-4d0c-9afa-c6e42ca855b4";

        public static int MergeFromSite(string extensionsDataPath, Game game, int siteTotalMinutes, SortedDictionary<DateTime, int> siteDatedMinutes)
        {
            if (string.IsNullOrEmpty(extensionsDataPath) || game == null) return 0;
            if (siteTotalMinutes <= 0 && (siteDatedMinutes == null || siteDatedMinutes.Count == 0)) return 0;

            var gaDir = Path.Combine(extensionsDataPath, GameActivityId, "GameActivity");
            if (!Directory.Exists(gaDir)) return 0;

            var file = Path.Combine(gaDir, game.Id.ToString() + ".json");
            JObject root;
            if (File.Exists(file))
            {
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var sr = new StreamReader(fs, Encoding.UTF8))
                {
                    var raw = sr.ReadToEnd();
                    root = string.IsNullOrWhiteSpace(raw) ? new JObject() : JObject.Parse(raw);
                }
            }
            else
            {
                root = new JObject
                {
                    ["SessionPlaytime"] = 0,
                    ["Items"] = new JArray(),
                    ["DateLastRefresh"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                    ["GameExist"] = true,
                    ["Id"] = game.Id.ToString(),
                    ["Name"] = game.Name ?? ""
                };
            }

            var items = root["Items"] as JArray;
            if (items == null)
            {
                items = new JArray();
                root["Items"] = items;
            }

            var byDaySec = new Dictionary<DateTime, long>();
            long existingTotalSec = 0;
            foreach (var t in items)
            {
                var it = t as JObject;
                if (it == null) continue;
                long sec = (long?)it["ElapsedSeconds"] ?? 0L;
                if (sec <= 0) continue;
                existingTotalSec += sec;

                DateTime when;
                var ds = it["DateSession"];
                if (ds == null) continue;
                if (ds.Type == JTokenType.Date) when = (DateTime)ds;
                else if (!DateTime.TryParse((string)ds, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out when)) continue;

                var day = (when.Kind == DateTimeKind.Utc ? when.ToLocalTime() : when).Date;
                long cur;
                byDaySec.TryGetValue(day, out cur);
                byDaySec[day] = cur + sec;
            }

            int added = 0;
            long addedSec = 0;
            var sourceId = game.SourceId == Guid.Empty ? Guid.Empty.ToString() : game.SourceId.ToString();
            var platformIds = new JArray();
            if (game.PlatformIds != null)
            {
                foreach (var pid in game.PlatformIds) platformIds.Add(pid.ToString());
            }

            if (siteDatedMinutes != null)
            {
                foreach (var kv in siteDatedMinutes)
                {
                    if (kv.Value <= 0) continue;
                    long wantedSec = (long)kv.Value * 60L;
                    long curSec;
                    byDaySec.TryGetValue(kv.Key.Date, out curSec);
                    if (wantedSec <= curSec) continue;

                    long deltaSec = wantedSec - curSec;
                    var sessionUtc = new DateTime(kv.Key.Year, kv.Key.Month, kv.Key.Day, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
                    items.Add(new JObject
                    {
                        ["SourceID"] = sourceId,
                        ["PlatformIDs"] = new JArray(platformIds),
                        ["GameActionName"] = "Backloggd",
                        ["IdConfiguration"] = 0,
                        ["DateSession"] = sessionUtc.ToString("o", CultureInfo.InvariantCulture),
                        ["ElapsedSeconds"] = deltaSec,
                        ["Details"] = new JArray()
                    });
                    byDaySec[kv.Key.Date] = curSec + deltaSec;
                    addedSec += deltaSec;
                    added++;
                }
            }

            long targetTotalSec = (long)siteTotalMinutes * 60L;
            long currentTotalSec = existingTotalSec + addedSec;
            if (targetTotalSec > currentTotalSec + 59L)
            {
                long remainderSec = targetTotalSec - currentTotalSec;
                var fallbackDay = (game.LastActivity ?? DateTime.Today).Date;
                var sessionUtc = new DateTime(fallbackDay.Year, fallbackDay.Month, fallbackDay.Day, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
                items.Add(new JObject
                {
                    ["SourceID"] = sourceId,
                    ["PlatformIDs"] = new JArray(platformIds),
                    ["GameActionName"] = "Backloggd",
                    ["IdConfiguration"] = 0,
                    ["DateSession"] = sessionUtc.ToString("o", CultureInfo.InvariantCulture),
                    ["ElapsedSeconds"] = remainderSec,
                    ["Details"] = new JArray()
                });
                addedSec += remainderSec;
                added++;
            }

            if (added == 0) return 0;

            root["SessionPlaytime"] = existingTotalSec + addedSec;
            root["DateLastRefresh"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            if (root["Id"] == null) root["Id"] = game.Id.ToString();
            if (root["Name"] == null) root["Name"] = game.Name ?? "";
            if (root["GameExist"] == null) root["GameExist"] = true;

            File.WriteAllText(file, root.ToString(Formatting.None), Encoding.UTF8);
            return added;
        }
    }
}
