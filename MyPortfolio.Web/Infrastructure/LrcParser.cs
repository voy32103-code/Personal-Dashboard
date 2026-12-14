using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MyPortfolio.Web.Infrastructure
{
    public class LrcLine
    {
        public double Time { get; set; }
        public string Text { get; set; } = string.Empty;
    }

    public static class LrcParser
    {
        private static readonly Regex Timestamp = new(
            @"\G\s*\[([0-9]{2,}):([0-9]{2})(?:[.:]([0-9]{2,3}))?\]", RegexOptions.Compiled);

        public static List<LrcLine> Parse(string? lrcContent)
        {
            var result = new List<LrcLine>();
            if (string.IsNullOrWhiteSpace(lrcContent))
                return result;

            var lines = lrcContent.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                var offset = 0;
                var times = new List<double>();
                while (true)
                {
                    var match = Timestamp.Match(line, offset);
                    if (!match.Success || !int.TryParse(match.Groups[1].Value, out var minutes)) break;
                    var fraction = match.Groups[3].Value;
                    var seconds = int.Parse(match.Groups[2].Value);
                    var subsecond = fraction.Length == 0 ? 0 : int.Parse(fraction) / Math.Pow(10, fraction.Length);
                    times.Add(minutes * 60d + seconds + subsecond);
                    offset += match.Length;
                }

                var text = line[offset..].Trim();
                foreach (var time in times)
                    result.Add(new LrcLine { Time = time, Text = text });
            }
            return result.OrderBy(l => l.Time).ToList();
        }
    }
}
