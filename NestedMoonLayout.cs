using System;
using System.Collections.Generic;

namespace DSPNestedMoons
{
    internal sealed class BodyLayout
    {
        internal BodyLayout(int bodyIndex, bool isGas)
        {
            BodyIndex = bodyIndex;
            IsGas = isGas;
            ParentIndex = -1;
            Children = new List<int>();
        }

        internal int BodyIndex { get; }
        internal bool IsGas { get; }
        internal int ParentIndex { get; set; }
        internal int Depth { get; set; }
        internal int OrbitIndex { get; set; }
        internal int SiblingNumber { get; set; }
        internal List<int> Children { get; }
    }

    internal static class NestedMoonLayoutGenerator
    {
        internal const double BaseMoonChance = 0.6;

        internal static BodyLayout[] Generate(IReadOnlyList<bool> gasFlags, int seed)
        {
            var random = new LayoutRandom(seed);
            return Generate(gasFlags, random.NextDouble);
        }

        internal static BodyLayout[] Generate(
            IReadOnlyList<bool> gasFlags,
            Func<double> nextDouble)
        {
            if (gasFlags == null)
            {
                throw new ArgumentNullException(nameof(gasFlags));
            }
            if (nextDouble == null)
            {
                throw new ArgumentNullException(nameof(nextDouble));
            }

            var layouts = new BodyLayout[gasFlags.Count];
            int cursor = 0;
            while (cursor < layouts.Length)
            {
                BodyLayout root = CreateBody(layouts, gasFlags, cursor++, -1, 0);
                AddChildrenDepthFirst(root, layouts, gasFlags, ref cursor, nextDouble);
            }

            for (int i = 0; i < layouts.Length; i++)
            {
                if (layouts[i].ParentIndex < 0)
                {
                    AssignSatelliteOrbits(layouts[i], layouts);
                }
            }

            return layouts;
        }

        internal static double GetHostChance(int hostDepth)
        {
            if (hostDepth < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(hostDepth));
            }

            return Math.Pow(BaseMoonChance, hostDepth + 1);
        }

        internal static float GetRadiusForDepth(int depth, float originalRadius)
        {
            if (depth == 3)
            {
                return 160f;
            }
            if (depth >= 4)
            {
                return 80f;
            }
            return originalRadius;
        }

        private static BodyLayout CreateBody(
            BodyLayout[] layouts,
            IReadOnlyList<bool> gasFlags,
            int bodyIndex,
            int parentIndex,
            int depth)
        {
            var body = new BodyLayout(bodyIndex, gasFlags[bodyIndex])
            {
                ParentIndex = parentIndex,
                Depth = depth
            };
            layouts[bodyIndex] = body;

            if (parentIndex >= 0)
            {
                layouts[parentIndex].Children.Add(bodyIndex);
            }

            return body;
        }

        private static void AddChildrenDepthFirst(
            BodyLayout parent,
            BodyLayout[] layouts,
            IReadOnlyList<bool> gasFlags,
            ref int cursor,
            Func<double> nextDouble)
        {
            double childChance = GetHostChance(parent.Depth);
            while (cursor < layouts.Length && nextDouble() < childChance)
            {
                BodyLayout child = CreateBody(
                    layouts,
                    gasFlags,
                    cursor++,
                    parent.BodyIndex,
                    parent.Depth + 1);
                AddChildrenDepthFirst(child, layouts, gasFlags, ref cursor, nextDouble);
            }
        }

        private static void AssignSatelliteOrbits(BodyLayout host, BodyLayout[] layouts)
        {
            int accumulatedOffset = 0;
            for (int i = 0; i < host.Children.Count; i++)
            {
                BodyLayout satellite = layouts[host.Children[i]];
                int clearance = satellite.IsGas
                    ? 3
                    : (satellite.Children.Count > 0 ? 1 : 0);

                satellite.SiblingNumber = i + 1;
                satellite.OrbitIndex = i + 1 + accumulatedOffset + clearance;
                accumulatedOffset += clearance * 2;

                AssignSatelliteOrbits(satellite, layouts);
            }
        }

        private sealed class LayoutRandom
        {
            private uint state;

            internal LayoutRandom(int seed)
            {
                state = unchecked((uint)seed) ^ 0x9E3779B9u;
                if (state == 0)
                {
                    state = 0x6D2B79F5u;
                }
            }

            internal double NextDouble()
            {
                uint value = state;
                value ^= value << 13;
                value ^= value >> 17;
                value ^= value << 5;
                state = value;
                return value / 4294967296.0;
            }
        }
    }
}
