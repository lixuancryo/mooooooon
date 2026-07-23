using System;
using System.Collections.Generic;
using System.Linq;
using DSPNestedMoons;

internal static class Program
{
    private static int Main()
    {
        try
        {
            VerifyProbabilities();
            VerifyDeepNestingAndRadii();
            VerifyProtectedSiblingOrbits();
            VerifySeedDeterminism();
            VerifyProbabilityDistribution();
            VerifyLayoutInvariantsAcrossSeeds();
            Console.WriteLine("All DSPNestedMoons layout tests passed.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static void VerifyProbabilities()
    {
        AssertNear(0.60, NestedMoonLayoutGenerator.GetHostChance(0), 1e-12, "planet chance");
        AssertNear(0.36, NestedMoonLayoutGenerator.GetHostChance(1), 1e-12, "moon chance");
        AssertNear(0.216, NestedMoonLayoutGenerator.GetHostChance(2), 1e-12, "third-level chance");
        AssertNear(0.1296, NestedMoonLayoutGenerator.GetHostChance(3), 1e-12, "fourth-level chance");
    }

    private static void VerifyDeepNestingAndRadii()
    {
        Queue<double> rolls = new Queue<double>(new[] { 0.1, 0.1, 0.1 });
        BodyLayout[] layout = NestedMoonLayoutGenerator.Generate(
            new[] { false, false, false, false },
            () => rolls.Count > 0 ? rolls.Dequeue() : 0.99);

        AssertEqual(-1, layout[0].ParentIndex, "root parent");
        AssertEqual(0, layout[1].ParentIndex, "first moon parent");
        AssertEqual(1, layout[2].ParentIndex, "second moon parent");
        AssertEqual(2, layout[3].ParentIndex, "third moon parent");
        AssertEqual(3, layout[3].Depth, "third moon depth");
        AssertNear(160f, NestedMoonLayoutGenerator.GetRadiusForDepth(3, 200f), 0f, "depth-three radius");
        AssertNear(80f, NestedMoonLayoutGenerator.GetRadiusForDepth(4, 200f), 0f, "depth-four radius");
        AssertNear(80f, NestedMoonLayoutGenerator.GetRadiusForDepth(8, 200f), 0f, "deep radius");
    }

    private static void VerifyProtectedSiblingOrbits()
    {
        Queue<double> rolls = new Queue<double>(new[]
        {
            0.1, 0.1, 0.99, 0.99,
            0.1, 0.99,
            0.1, 0.99
        });
        BodyLayout[] layout = NestedMoonLayoutGenerator.Generate(
            new[] { false, false, false, true, false },
            () => rolls.Count > 0 ? rolls.Dequeue() : 0.99);

        AssertEqual(0, layout[1].ParentIndex, "protected moon parent");
        AssertEqual(1, layout[2].ParentIndex, "nested child parent");
        AssertEqual(0, layout[3].ParentIndex, "gas moon parent");
        AssertEqual(0, layout[4].ParentIndex, "outer moon parent");
        AssertEqual(2, layout[1].OrbitIndex, "moon-with-child orbit");
        AssertEqual(7, layout[3].OrbitIndex, "gas moon orbit");
        AssertEqual(11, layout[4].OrbitIndex, "outer moon orbit");
    }

    private static void VerifySeedDeterminism()
    {
        bool[] gasFlags = { false, true, false, false, true, false, false, false };
        BodyLayout[] first = NestedMoonLayoutGenerator.Generate(gasFlags, 1234567);
        BodyLayout[] second = NestedMoonLayoutGenerator.Generate(gasFlags, 1234567);

        for (int i = 0; i < first.Length; i++)
        {
            AssertEqual(first[i].ParentIndex, second[i].ParentIndex, $"deterministic parent {i}");
            AssertEqual(first[i].OrbitIndex, second[i].OrbitIndex, $"deterministic orbit {i}");
        }
    }

    private static void VerifyProbabilityDistribution()
    {
        const int samples = 50000;
        int planetsWithMoon = 0;
        bool[] gasFlags = { false, false };
        for (int seed = 1; seed <= samples; seed++)
        {
            BodyLayout[] layout = NestedMoonLayoutGenerator.Generate(gasFlags, seed);
            if (layout[1].ParentIndex == 0)
            {
                planetsWithMoon++;
            }
        }

        double observed = planetsWithMoon / (double)samples;
        AssertNear(0.60, observed, 0.01, "observed planet moon chance");
    }

    private static void VerifyLayoutInvariantsAcrossSeeds()
    {
        for (int seed = 1; seed <= 2000; seed++)
        {
            int count = 2 + seed % 23;
            bool[] gasFlags = Enumerable.Range(0, count)
                .Select(index => (seed + index * 7) % 11 == 0)
                .ToArray();
            BodyLayout[] layout = NestedMoonLayoutGenerator.Generate(gasFlags, seed * 7919);

            for (int i = 0; i < layout.Length; i++)
            {
                BodyLayout body = layout[i];
                if (body.ParentIndex < 0)
                {
                    AssertEqual(0, body.Depth, $"root depth, seed {seed}, body {i}");
                    continue;
                }

                Assert(body.ParentIndex < i, $"parent must precede child, seed {seed}, body {i}");
                AssertEqual(
                    layout[body.ParentIndex].Depth + 1,
                    body.Depth,
                    $"child depth, seed {seed}, body {i}");
            }

            foreach (BodyLayout host in layout)
            {
                int previousOrbit = 0;
                foreach (int childIndex in host.Children)
                {
                    BodyLayout child = layout[childIndex];
                    Assert(child.OrbitIndex > previousOrbit, $"orbits must increase, seed {seed}");
                    previousOrbit = child.OrbitIndex;

                    int clearance = child.IsGas ? 3 : (child.Children.Count > 0 ? 1 : 0);
                    foreach (int siblingIndex in host.Children)
                    {
                        if (siblingIndex == childIndex)
                        {
                            continue;
                        }

                        int distance = Math.Abs(layout[siblingIndex].OrbitIndex - child.OrbitIndex);
                        Assert(distance > clearance, $"protected orbit violated, seed {seed}");
                    }
                }
            }
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void AssertEqual(int expected, int actual, string message)
    {
        if (expected != actual)
        {
            throw new InvalidOperationException($"{message}: expected {expected}, actual {actual}");
        }
    }

    private static void AssertNear(double expected, double actual, double tolerance, string message)
    {
        if (Math.Abs(expected - actual) > tolerance)
        {
            throw new InvalidOperationException(
                $"{message}: expected {expected}, actual {actual}, tolerance {tolerance}");
        }
    }
}
