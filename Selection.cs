using System;
using System.Collections.Generic;
using System.Linq;

namespace GameShow
{
    internal sealed class Selection
    {
        internal const int Start = 3;
        internal const int DurationMs = 3400;
        private readonly IList<Game> sequence;
        internal readonly int Stop;

        internal Selection(IList<Game> games, int stop, Random order)
        {
            Stop = stop;
            var cards = new List<Game>();
            while (cards.Count < stop + 5)
            {
                var batch = games.ToArray();
                for (int i = batch.Length - 1; i > 0; i--)
                {
                    int j = order.Next(i + 1);
                    var swap = batch[i]; batch[i] = batch[j]; batch[j] = swap;
                }
                cards.AddRange(batch);
            }
            sequence = cards;
        }

        internal double Position(double fraction)
        {
            double remaining = 1 - Math.Max(0, Math.Min(1, fraction));
            return Stop - (Stop - Start) * remaining * remaining * remaining;
        }

        internal Game VisibleAt(int index, int current)
        {
            return index >= 0 && index <= Math.Min(current, Stop) ? sequence[index] : null;
        }
    }
}
