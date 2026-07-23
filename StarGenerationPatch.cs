using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DSPNestedMoons
{
    [HarmonyPatch(typeof(StarGen), nameof(StarGen.CreateStarPlanets))]
    internal static class StarGenerationPatch
    {
        private const double StarGravity = 1.3538551990520382E-06;
        private const double SatelliteGravity = 1.0830842106853677E-08;
        private const double FourPiSquared = 39.47841760435743;

        internal static void ValidateTarget()
        {
            MethodInfo target = AccessTools.Method(
                typeof(StarGen),
                nameof(StarGen.CreateStarPlanets),
                new[] { typeof(GalaxyData), typeof(StarData), typeof(GameDesc) });

            if (target == null || target.ReturnType != typeof(void) || !target.IsStatic)
            {
                throw new MissingMethodException(
                    "StarGen.CreateStarPlanets(GalaxyData, StarData, GameDesc) has changed.");
            }
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.First)]
        [HarmonyBefore(Plugin.DspAddPlanetGuid)]
        private static void CreateStarPlanetsPostfix(GalaxyData galaxy, StarData star)
        {
            if (galaxy == null || star?.planets == null || star.planets.Length < 2)
            {
                return;
            }

            ApplyNaturalLayout(galaxy, star);
            Plugin.DspAddPlanetCompatibility.RequireOrderedPoseUpdates();
        }

        private static void ApplyNaturalLayout(GalaxyData galaxy, StarData star)
        {
            PlanetData[] bodies = star.planets;
            var gasFlags = new bool[bodies.Length];
            var anchors = new List<OrbitAnchor>();

            for (int i = 0; i < bodies.Length; i++)
            {
                PlanetData body = bodies[i];
                if (body == null)
                {
                    throw new InvalidOperationException(
                        $"Star {star.id} contains an empty body slot at index {i}.");
                }

                gasFlags[i] = body.type == EPlanetType.Gas;
                if (body.orbitAroundPlanet == null)
                {
                    anchors.Add(new OrbitAnchor(body.orbitIndex, body.orbitRadius));
                }
            }

            int layoutSeed = unchecked(star.seed * 397 ^ star.id * 7919 ^ 0x4D6F6F6E);
            BodyLayout[] layouts = NestedMoonLayoutGenerator.Generate(gasFlags, layoutSeed);

            int rootOrdinal = 0;
            int lastRootOrbitIndex = 0;
            int maximumDepth = 0;
            for (int i = 0; i < layouts.Length; i++)
            {
                BodyLayout layout = layouts[i];
                PlanetData body = bodies[i];
                maximumDepth = Math.Max(maximumDepth, layout.Depth);

                if (layout.ParentIndex < 0)
                {
                    OrbitAnchor anchor = rootOrdinal < anchors.Count
                        ? anchors[rootOrdinal]
                        : CreateAdditionalRootAnchor(star, lastRootOrbitIndex + 1);

                    body.orbitAroundPlanet = null;
                    body.orbitAround = 0;
                    body.orbitIndex = anchor.OrbitIndex;
                    body.number = rootOrdinal + 1;
                    body.orbitRadius = anchor.OrbitRadius;
                    body.sunDistance = body.orbitRadius;
                    body.orbitalPeriod = CalculateOrbitPeriod(
                        body.orbitRadius,
                        StarGravity * star.mass);

                    lastRootOrbitIndex = body.orbitIndex;
                    rootOrdinal++;
                }
                else
                {
                    PlanetData parent = bodies[layout.ParentIndex];
                    body.orbitAroundPlanet = parent;
                    body.orbitAround = parent.number;
                    body.orbitIndex = layout.OrbitIndex;
                    body.number = layout.SiblingNumber;
                    body.orbitRadius = CalculateSatelliteOrbitRadius(star, parent, body);
                    body.sunDistance = GetRootOrbitRadius(parent);
                    body.orbitalPeriod = CalculateOrbitPeriod(
                        body.orbitRadius,
                        SatelliteGravity);
                }

                ApplyDepthRadius(galaxy, body, layout.Depth);
                UpdateRuntimeRotations(body);
                UpdateLuminosity(body);
                body.singularity &= ~EPlanetSingularity.MultipleSatellites;
            }

            for (int i = 0; i < layouts.Length; i++)
            {
                if (layouts[i].Children.Count > 0)
                {
                    bodies[i].singularity |= EPlanetSingularity.MultipleSatellites;
                }
            }

            Plugin.DspAddPlanetCompatibility.RequireOrderedPoseUpdates();
        }

        private static OrbitAnchor CreateAdditionalRootAnchor(StarData star, int requestedIndex)
        {
            int orbitIndex = Math.Max(1, requestedIndex);
            float orbitRadius;
            if (orbitIndex < StarGen.orbitRadius.Length)
            {
                orbitRadius = StarGen.orbitRadius[orbitIndex] * star.orbitScaler;
            }
            else
            {
                int lastIndex = StarGen.orbitRadius.Length - 1;
                float extraSpacing = StarGen.orbitRadius[lastIndex] - StarGen.orbitRadius[lastIndex - 1];
                orbitRadius = (
                    StarGen.orbitRadius[lastIndex] +
                    extraSpacing * (orbitIndex - lastIndex)) * star.orbitScaler;
            }

            return new OrbitAnchor(orbitIndex, orbitRadius);
        }

        private static float CalculateSatelliteOrbitRadius(
            StarData star,
            PlanetData parent,
            PlanetData satellite)
        {
            var random = new DotNet35Random(satellite.infoSeed);
            double first = random.NextDouble();
            double second = random.NextDouble();
            float randomScale = Mathf.Pow(1.2f, (float)(first * (second - 0.5) * 0.5));
            float spacing = (1600f * satellite.orbitIndex + 200f) *
                Mathf.Pow(star.orbitScaler, 0.3f) *
                Mathf.Lerp(randomScale, 1f, 0.5f);

            return (spacing + parent.realRadius) / 40000f;
        }

        private static double CalculateOrbitPeriod(float orbitRadius, double gravity)
        {
            double radius = orbitRadius;
            return Math.Sqrt(FourPiSquared * radius * radius * radius / gravity);
        }

        private static float GetRootOrbitRadius(PlanetData body)
        {
            PlanetData current = body;
            while (current.orbitAroundPlanet != null)
            {
                current = current.orbitAroundPlanet;
            }
            return current.orbitRadius;
        }

        private static void ApplyDepthRadius(GalaxyData galaxy, PlanetData body, int depth)
        {
            float radius = NestedMoonLayoutGenerator.GetRadiusForDepth(depth, body.radius);
            if (Math.Abs(radius - body.radius) < 0.01f)
            {
                return;
            }

            body.radius = radius;
            if (body.type != EPlanetType.Gas)
            {
                body.scale = 1f;
                body.precision = 200;
                body.segment = 5;
            }

            if (body.id >= 0 && body.id < galaxy.astrosData.Length)
            {
                galaxy.astrosData[body.id].uRadius = body.realRadius;
            }
        }

        private static void UpdateRuntimeRotations(PlanetData body)
        {
            Quaternion localOrbitRotation =
                Quaternion.AngleAxis(body.orbitLongitude, Vector3.up) *
                Quaternion.AngleAxis(body.orbitInclination, Vector3.forward);

            body.runtimeOrbitRotation = body.orbitAroundPlanet == null
                ? localOrbitRotation
                : body.orbitAroundPlanet.runtimeOrbitRotation * localOrbitRotation;
            body.runtimeSystemRotation =
                body.runtimeOrbitRotation * Quaternion.AngleAxis(body.obliquity, Vector3.forward);
        }

        private static void UpdateLuminosity(PlanetData body)
        {
            body.luminosity = Mathf.Pow(
                body.star.lightBalanceRadius / (body.sunDistance + 0.01f),
                0.6f);
            if (body.luminosity > 1f)
            {
                body.luminosity = Mathf.Log(body.luminosity) + 1f;
                body.luminosity = Mathf.Log(body.luminosity) + 1f;
                body.luminosity = Mathf.Log(body.luminosity) + 1f;
            }
            body.luminosity = Mathf.Round(body.luminosity * 100f) / 100f;
        }

        private readonly struct OrbitAnchor
        {
            internal OrbitAnchor(int orbitIndex, float orbitRadius)
            {
                OrbitIndex = orbitIndex;
                OrbitRadius = orbitRadius;
            }

            internal int OrbitIndex { get; }
            internal float OrbitRadius { get; }
        }
    }
}
