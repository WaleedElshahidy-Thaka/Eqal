using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Thaka.Graphics.Editor
{
    // Places each level's cutoff between the strongest machine that couldn't hold the target fps on it
    // and the weakest one that could. With no evidence either way, the current cutoff stays.
    static class CutoffSuggester
    {
        const float Margin = 0.01f;

        public class Machine
        {
            public CalibrationReport report;
            public float score;
        }

        public static List<float> Suggest(IList<Machine> machines, string[] levelNames, ThakaGraphicsSettings settings, List<string> notes)
        {
            var current = settings.levelCutoffs.Count == levelNames.Length - 1
                ? settings.levelCutoffs
                : Scoring.EvenCutoffs(levelNames.Length);
            var suggested = new List<float>();
            float previous = 0f;

            for (int level = 1; level < levelNames.Length; level++)
            {
                var passed = new List<float>();
                var failed = new List<float>();
                foreach (var machine in machines)
                {
                    var result = machine.report.levels.FirstOrDefault(l => l.name == levelNames[level]);
                    if (result == null)
                        continue;
                    (result.averageFps >= settings.targetFps ? passed : failed).Add(machine.score);
                }

                float cutoff = current[level - 1];
                if (passed.Count > 0 && failed.Count > 0)
                {
                    float weakestPass = passed.Min();
                    float strongestFail = failed.Max();
                    if (strongestFail < weakestPass)
                        cutoff = (strongestFail + weakestPass) / 2f;
                    else
                    {
                        cutoff = strongestFail + Margin;
                        notes.Add($"{levelNames[level]}: a machine scoring {strongestFail:0.00} missed {settings.targetFps:0} fps but one scoring " +
                                  $"{weakestPass:0.00} held it, so the score doesn't separate them; the cutoff keeps the slower one out.");
                    }
                }
                else if (passed.Count > 0)
                    cutoff = Mathf.Min(cutoff, passed.Min());
                else if (failed.Count > 0)
                    cutoff = Mathf.Max(cutoff, failed.Max() + Margin);

                cutoff = Mathf.Clamp01(Mathf.Max(cutoff, previous));
                suggested.Add(Mathf.Round(cutoff * 100f) / 100f);
                previous = cutoff;
            }
            return suggested;
        }
    }
}
