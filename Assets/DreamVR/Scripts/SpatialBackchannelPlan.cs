using System;
using System.Collections.Generic;

public enum ListeningCue { Hold, Continue, Notice, Acknowledge }

internal static class SpatialBackchannelPlan
{
    public static ListeningCue[] Arrange(IReadOnlyList<ListeningCue> responses, bool randomized, int seed)
    {
        var plan = new ListeningCue[responses.Count];
        for (int index = 0; index < plan.Length; index++)
            plan[index] = responses[index];

        if (!randomized)
            return plan;

        // Shuffling holds as well as visible cues preserves each cue count and randomizes placement.
        var random = new Random(seed);
        for (int index = plan.Length - 1; index > 0; index--)
        {
            int other = random.Next(index + 1);
            (plan[index], plan[other]) = (plan[other], plan[index]);
        }

        return plan;
    }
}
