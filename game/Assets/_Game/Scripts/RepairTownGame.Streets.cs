using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Street network around the workshop block. Two side streets end in a turning bulb by the park, the
    // main street has a parking strip and a pavement on its far side, a bus stop, and two crossings with
    // traffic lights. Street lamps line every pavement and light up at night. The park has a fountain plaza.
    public sealed partial class RepairTownGame
    {
        private const float WestStreetX = -24.5f;
        private const float EastStreetX = 35.5f;
        private const float SideStreetWidth = 3.3f;
        private const float SidewalkOffset = 2.45f;
        private const float SidewalkWidth = 1.6f;
        // Side streets run the whole map north to south and cross the main street.
        private const float MapNorthZ = 105f;
        private const float MapSouthZ = -75f;
        private const float NorthWalkZ = -5.3f;
        private const float ParkingZ = -10.65f;
        private const float SouthWalkZ = -12.45f;
        private const float BackWalkZ = 8.2f;
        private const float ParkWalkZ = 22.6f;
        // Far outside the widest view, so people and cars come and go out of sight.
        private const float MapWestX = -75f;
        private const float MapEastX = 105f;
        private const float BusStopX = 27.4f;
        private const float BusDoorX = 25.0f;
        private static readonly Vector3 PlazaCenter = new Vector3(5.5f, 0f, 26f);
        private static readonly Color Pavement = new Color(0.91f, 0.82f, 0.66f);
        // Parallel parking bays on the far side of the main street, clear of both crossings.
        private static readonly float[] ParkingBays = { -19.6f, -16.0f, 2.2f, 5.8f, 9.4f, 13.0f, 28.6f };
        private static readonly Color SignalOff = new Color(0.16f, 0.20f, 0.24f);

        private readonly List<Rect> crosswalks = new List<Rect>();
        // Busy: someone is on the zebra. Wanted: someone waits at the kerb, so cars that can still stop in time do.
        private readonly List<bool> crosswalkBusy = new List<bool>();
        private readonly List<bool> crosswalkWanted = new List<bool>();
        private readonly List<TrafficSignal> crosswalkSignals = new List<TrafficSignal>();
        private readonly List<Rect> junctions = new List<Rect>();
        private Transform fountainSpray;

        // Lights at a crossing: cars get green, amber, then red while people walk.
        private sealed class TrafficSignal
        {
            public float offset;
            public readonly List<Renderer> carRed = new List<Renderer>();
            public readonly List<Renderer> carAmber = new List<Renderer>();
            public readonly List<Renderer> carGreen = new List<Renderer>();
            public readonly List<Renderer> walkRed = new List<Renderer>();
            public readonly List<Renderer> walkGreen = new List<Renderer>();
            public int shown = -1;
        }

        private enum SignalPhase { CarGreen, CarAmber, AllRed, Walk, WalkEnding }
        private const float SignalCycle = 24f;

        private static SignalPhase PhaseOf(TrafficSignal signal)
        {
            float t = Mathf.Repeat(Time.time + signal.offset, SignalCycle);
            if (t < 13f) return SignalPhase.CarGreen;
            if (t < 15f) return SignalPhase.CarAmber;
            if (t < 16f) return SignalPhase.AllRed;
            if (t < 21f) return SignalPhase.Walk;
            return SignalPhase.WalkEnding;
        }

        private static float WalkTimeLeft(TrafficSignal signal)
        {
            return 21f - Mathf.Repeat(Time.time + signal.offset, SignalCycle);
        }

        // Flat street pieces go under the static ground root; the fountain spray stays live.
        private void BuildStreetNetwork(Transform ground)
        {
            foreach (float street in new[] { WestStreetX, EastStreetX })
            {
                // Sits a little above the main street so its markings never flicker at the junction.
                Cube("Side street", new Vector3(street, 0.045f, (MapNorthZ + MapSouthZ) * 0.5f), new Vector3(SideStreetWidth, 0.07f, MapNorthZ - MapSouthZ), Road, ground);
                for (float z = MapSouthZ + 2f; z < MapNorthZ; z += 4f)
                    if ((z < -15f || z > -2f) && (z < 20.5f || z > 24.5f))
                        Cube("Side street marking", new Vector3(street, 0.087f, z), new Vector3(0.07f, 0.01f, 1.8f), Cream, ground);
                for (int side = -1; side <= 1; side += 2)
                {
                    Cube("Side sidewalk", new Vector3(street + side * SidewalkOffset, 0.02f, (MapNorthZ - 3.1f) * 0.5f), new Vector3(SidewalkWidth, 0.08f, MapNorthZ + 3.1f), Pavement, ground);
                    Cube("Side sidewalk", new Vector3(street + side * SidewalkOffset, 0.02f, (MapSouthZ + SouthWalkZ - 0.8f) * 0.5f), new Vector3(SidewalkWidth, 0.08f, SouthWalkZ - 0.8f - MapSouthZ), Pavement, ground);
                }
                // Zebras where the far pavement and the park path cross; a stop line for northbound cars.
                for (int stripe = 0; stripe < 3; stripe++)
                {
                    Cube("Side zebra", new Vector3(street, 0.088f, SouthWalkZ - 0.55f + stripe * 0.55f), new Vector3(2.9f, 0.012f, 0.3f), Cream, ground);
                    Cube("Side zebra", new Vector3(street, 0.088f, ParkWalkZ - 0.45f + stripe * 0.45f), new Vector3(2.9f, 0.012f, 0.28f), Cream, ground);
                }
                crosswalks.Add(new Rect(street - SideStreetWidth * 0.5f, SouthWalkZ - 0.8f, SideStreetWidth, 1.6f));
                crosswalkSignals.Add(null);
                crosswalks.Add(new Rect(street - SideStreetWidth * 0.5f, ParkWalkZ - 0.7f, SideStreetWidth, 1.4f));
                crosswalkSignals.Add(null);
                Cube("Side street stop line", new Vector3(street + 0.8f, 0.088f, SouthWalkZ - 1.0f), new Vector3(1.5f, 0.012f, 0.18f), Cream, ground);
                // Zebra across the side street on the front pavement line.
                for (int stripe = 0; stripe < 4; stripe++)
                    Cube("Side zebra", new Vector3(street, 0.088f, -6.0f + stripe * 0.48f), new Vector3(2.9f, 0.012f, 0.3f), Cream, ground);
                crosswalks.Add(new Rect(street - SideStreetWidth * 0.5f, -6.3f, SideStreetWidth, 2.0f));
                crosswalkSignals.Add(null);
                junctions.Add(new Rect(street - SideStreetWidth * 0.5f - 0.3f, -9.65f, SideStreetWidth + 0.6f, 3.3f));
                // Stop line before the zebra for cars leaving the side street.
                Cube("Side street stop line", new Vector3(street - 0.8f, 0.088f, -3.05f), new Vector3(1.5f, 0.012f, 0.18f), Cream, ground);
            }
            BuildParkingStrip(ground);
            // Two signal-controlled crossings over the main street; the stripes continue over the parking strip.
            for (int stripe = 0; stripe < 3; stripe++)
            {
                Cube("Workshop pedestrian crossing", new Vector3(21.2f + stripe * 0.8f, 0.065f, -7.95f), new Vector3(0.5f, 0.012f, 2.8f), Cream, ground);
                Cube("Parking strip crossing", new Vector3(21.2f + stripe * 0.8f, 0.075f, ParkingZ), new Vector3(0.5f, 0.012f, 1.8f), Cream, ground);
            }
            for (int stripe = 0; stripe < 6; stripe++)
                Cube("Parking strip crossing", new Vector3(-8.7f + stripe * 1.15f, 0.075f, ParkingZ), new Vector3(0.58f, 0.012f, 1.8f), Cream, ground);
            crosswalks.Add(new Rect(20.8f, -9.65f, 2.4f, 3.3f));
            crosswalkSignals.Add(BuildSignal(20.8f, 23.2f, 0f, ground));
            crosswalks.Add(new Rect(-9.0f, -9.65f, 6.4f, 3.3f));
            crosswalkSignals.Add(BuildSignal(-9.0f, -2.6f, 9f, ground));
            for (int c = 0; c < crosswalks.Count; c++) { crosswalkBusy.Add(false); crosswalkWanted.Add(false); }
            BuildBusStop(ground);
            BuildStreetLamps(ground);

            // Plaza with a fountain in the park, reached from the park path.
            Color stone = new Color(0.80f, 0.78f, 0.72f), water = new Color(0.45f, 0.72f, 0.86f);
            Cylinder("Plaza border", PlazaCenter + new Vector3(0f, 0.028f, 0f), new Vector3(7.8f, 0.012f, 7.8f), Color.Lerp(Pavement, Road, 0.25f), ground);
            Cylinder("Plaza paving", PlazaCenter + new Vector3(0f, 0.036f, 0f), new Vector3(7.2f, 0.012f, 7.2f), Pavement, ground);
            Cylinder("Fountain basin", PlazaCenter + new Vector3(0f, 0.25f, 0f), new Vector3(3.2f, 0.25f, 3.2f), stone, ground);
            Cylinder("Fountain water", PlazaCenter + new Vector3(0f, 0.49f, 0f), new Vector3(2.9f, 0.02f, 2.9f), water, ground);
            Cylinder("Fountain pillar", PlazaCenter + new Vector3(0f, 0.95f, 0f), new Vector3(0.4f, 0.45f, 0.4f), stone, ground);
            Cylinder("Fountain bowl", PlazaCenter + new Vector3(0f, 1.42f, 0f), new Vector3(1.3f, 0.08f, 1.3f), stone, ground);
            Transform live = new GameObject("Plaza live").transform;
            fountainSpray = Sphere("Fountain spray", PlazaCenter + new Vector3(0f, 1.65f, 0f), new Vector3(0.55f, 0.4f, 0.55f), water, live).transform;
            // Benches face the fountain (bench fronts face -z at yaw 0).
            PlaceSizedModel("KenneyFurniture/bench", "Plaza bench", PlazaCenter + new Vector3(0f, 0.44f, 2.9f), new Vector3(1.35f, 0.83f, 0.62f), 0f, live);
            PlaceSizedModel("KenneyFurniture/bench", "Plaza bench", PlazaCenter + new Vector3(2.9f, 0.44f, 0f), new Vector3(1.35f, 0.83f, 0.62f), 90f, live);
            PlaceSizedModel("KenneyFurniture/bench", "Plaza bench", PlazaCenter + new Vector3(-2.9f, 0.44f, 0f), new Vector3(1.35f, 0.83f, 0.62f), -90f, live);
            string[] flowers = { "KenneyNature/flower_redA", "KenneyNature/flower_yellowA", "KenneyNature/flower_purpleA", "KenneyNature/flower_yellowB" };
            for (int i = 0; i < 8; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI / 4f;
                Vector3 p = PlazaCenter + new Vector3(Mathf.Cos(angle) * 4.2f, 0f, Mathf.Sin(angle) * 4.2f);
                if (p.z < PlazaCenter.z - 3f) continue; // keep the entrance from the park path open
                PlaceSizedModel(flowers[i % flowers.Length], "Plaza flowers", p, new Vector3(0.7f, 0.5f, 0.7f), i * 45f, live, true, 0.02f);
            }
        }

        // Parking strip with painted bays between the main street and the far pavement.
        private static void BuildParkingStrip(Transform ground)
        {
            Color asphalt = Color.Lerp(Road, Cream, 0.12f), line = new Color(0.96f, 0.95f, 0.90f);
            Cube("Parking strip", new Vector3(16.5f, 0.03f, ParkingZ), new Vector3(229f, 0.07f, 2.0f), asphalt, ground);
            // In three pieces, so it never crosses the side streets.
            float[] kerbEnds = { -98f, WestStreetX - SideStreetWidth * 0.5f, WestStreetX + SideStreetWidth * 0.5f, EastStreetX - SideStreetWidth * 0.5f, EastStreetX + SideStreetWidth * 0.5f, 131f };
            for (int k = 0; k < kerbEnds.Length; k += 2)
                Cube("Parking kerb", new Vector3((kerbEnds[k] + kerbEnds[k + 1]) * 0.5f, 0.07f, ParkingZ - 1.02f), new Vector3(kerbEnds[k + 1] - kerbEnds[k], 0.1f, 0.12f), new Color(0.80f, 0.79f, 0.75f), ground);
            foreach (float bay in ParkingBays)
                for (int end = -1; end <= 1; end += 2)
                    Cube("Parking bay line", new Vector3(bay + end * 1.8f, 0.07f, ParkingZ - 0.05f), new Vector3(0.08f, 0.01f, 1.7f), line, ground);
            foreach (float x in new[] { -17.8f, 7.6f, 30.4f })
            {
                Cylinder("Parking sign post", new Vector3(x, 0.9f, SouthWalkZ - 0.65f), new Vector3(0.07f, 0.9f, 0.07f), Navy, ground);
                SoftCube("Parking sign", new Vector3(x, 1.95f, SouthWalkZ - 0.65f), new Vector3(0.55f, 0.55f, 0.06f), new Color(0.22f, 0.45f, 0.80f), ground);
                SoftCube("Parking sign letter", new Vector3(x, 1.95f, SouthWalkZ - 0.69f), new Vector3(0.16f, 0.34f, 0.02f), Color.white, ground);
            }
        }

        // Traffic lights on both kerbs: a car head facing each lane and a small walk/stop head for people.
        private TrafficSignal BuildSignal(float xMin, float xMax, float offset, Transform ground)
        {
            TrafficSignal signal = new TrafficSignal { offset = offset };
            Color pole = new Color(0.30f, 0.33f, 0.36f);
            // North kerb serves westbound cars (they arrive from the east), south kerb eastbound ones.
            Vector3[] feet = { new Vector3(xMax + 0.45f, 0f, -6.05f), new Vector3(xMin - 0.45f, 0f, -9.95f) };
            for (int k = 0; k < feet.Length; k++)
            {
                Vector3 f = feet[k];
                float face = k == 0 ? 1f : -1f; // the car head faces the oncoming lane along x
                Cylinder("Signal pole", f + new Vector3(0f, 1.55f, 0f), new Vector3(0.1f, 1.55f, 0.1f), pole, ground);
                Vector3 head = f + new Vector3(face * 0.2f, 2.75f, 0f);
                SoftCube("Signal head", head, new Vector3(0.2f, 0.78f, 0.3f), Navy, ground);
                signal.carRed.Add(Sphere("Signal red", head + new Vector3(face * 0.11f, 0.24f, 0f), new Vector3(0.05f, 0.17f, 0.17f), SignalOff, ground).GetComponent<Renderer>());
                signal.carAmber.Add(Sphere("Signal amber", head + new Vector3(face * 0.11f, 0f, 0f), new Vector3(0.05f, 0.17f, 0.17f), SignalOff, ground).GetComponent<Renderer>());
                signal.carGreen.Add(Sphere("Signal green", head + new Vector3(face * 0.11f, -0.24f, 0f), new Vector3(0.05f, 0.17f, 0.17f), SignalOff, ground).GetComponent<Renderer>());
                // Walk head faces across the street, toward people waiting on the other kerb.
                float across = k == 0 ? -1f : 1f;
                Vector3 walk = f + new Vector3(0f, 1.75f, across * 0.16f);
                SoftCube("Walk signal head", walk, new Vector3(0.24f, 0.42f, 0.16f), Navy, ground);
                signal.walkRed.Add(SoftCube("Walk signal stop", walk + new Vector3(0f, 0.09f, across * 0.085f), new Vector3(0.14f, 0.14f, 0.02f), SignalOff, ground).GetComponent<Renderer>());
                signal.walkGreen.Add(SoftCube("Walk signal go", walk + new Vector3(0f, -0.09f, across * 0.085f), new Vector3(0.14f, 0.14f, 0.02f), SignalOff, ground).GetComponent<Renderer>());
            }
            return signal;
        }

        private static void ShowSignal(TrafficSignal signal)
        {
            SignalPhase phase = PhaseOf(signal);
            bool walkBlink = phase == SignalPhase.WalkEnding && Mathf.Repeat(Time.time, 0.6f) < 0.3f;
            int state = (int)phase * 2 + (walkBlink ? 1 : 0);
            if (state == signal.shown) return;
            signal.shown = state;
            SetSignalLamps(signal.carRed, phase == SignalPhase.AllRed || phase == SignalPhase.Walk || phase == SignalPhase.WalkEnding, new Color(0.95f, 0.22f, 0.20f));
            SetSignalLamps(signal.carAmber, phase == SignalPhase.CarAmber, new Color(1f, 0.72f, 0.15f));
            SetSignalLamps(signal.carGreen, phase == SignalPhase.CarGreen, new Color(0.25f, 0.88f, 0.45f));
            SetSignalLamps(signal.walkGreen, phase == SignalPhase.Walk || walkBlink, new Color(0.25f, 0.88f, 0.45f));
            SetSignalLamps(signal.walkRed, phase != SignalPhase.Walk && !walkBlink, new Color(0.95f, 0.22f, 0.20f));
        }

        private static void SetSignalLamps(List<Renderer> lamps, bool on, Color color)
        {
            Material material = on ? GlowMaterial(color) : MaterialFor(SignalOff);
            foreach (Renderer lamp in lamps) lamp.sharedMaterial = material;
        }

        // Shelter with a bench and an ad panel that shows the company logo during flyer and billboard campaigns.
        private void BuildBusStop(Transform ground)
        {
            Vector3 c = new Vector3(BusStopX, 0f, -3.45f);
            Color frame = new Color(0.22f, 0.45f, 0.55f);
            for (int side = -1; side <= 1; side += 2)
                Cylinder("Bus shelter post", c + new Vector3(side * 1.45f, 1.15f, -0.35f), new Vector3(0.07f, 1.15f, 0.07f), frame, ground);
            SoftCube("Bus shelter roof", c + new Vector3(0f, 2.36f, -0.1f), new Vector3(3.3f, 0.12f, 1.15f), frame, ground);
            SoftCube("Bus shelter back", c + new Vector3(0f, 1.25f, 0.32f), new Vector3(3.0f, 1.9f, 0.06f), new Color(0.70f, 0.84f, 0.90f), ground);
            PlaceSizedModel("KenneyFurniture/bench", "Bus shelter bench", c + new Vector3(0.4f, 0.44f, 0.05f), new Vector3(1.35f, 0.83f, 0.5f), 0f, null);
            // The ad face, text and pulsing logo change at runtime, so they stay out of the static batch.
            Transform live = new GameObject("Bus stop live").transform;
            AdBoard(c + new Vector3(-0.85f, 1.35f, 0.26f), new Vector2(1.1f, 1.3f), ground, live, CampaignKind.Flyers, CampaignKind.RoadBillboards);
            Vector3 sign = new Vector3(BusDoorX - 0.6f, 0f, -6.0f);
            Cylinder("Bus stop pole", sign + new Vector3(0f, 1.2f, 0f), new Vector3(0.06f, 1.2f, 0.06f), new Color(0.75f, 0.76f, 0.78f), ground);
            Cylinder("Bus stop sign", sign + new Vector3(0f, 2.45f, 0f), new Vector3(0.55f, 0.03f, 0.55f), new Color(0.22f, 0.62f, 0.38f), ground).transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            SoftCube("Bus stop kerb paint", new Vector3(BusStopX, 0.067f, -6.6f), new Vector3(7.0f, 0.012f, 0.18f), new Color(0.98f, 0.80f, 0.25f), ground);
        }

        // Lamps along the far pavement, the outer side-street pavements and the park path.
        private static void BuildStreetLamps(Transform ground)
        {
            for (float x = -60f; x <= 90f; x += 12f)
                if (Mathf.Abs(x + 5.8f) > 3.5f && Mathf.Abs(x - 22f) > 2.5f && !OnSideStreet(x, 3.6f)) StreetLamp(new Vector3(x, 0f, SouthWalkZ - 0.65f), ground);
            foreach (float street in new[] { WestStreetX, EastStreetX })
                for (float z = -50f; z < 60f; z += 8f)
                {
                    if ((z > -16f && z < 0f) || (z > 20f && z < 25f)) continue; // main street and park path have their own
                    float x = street < 0f ? street - SidewalkOffset - 0.6f : street + SidewalkOffset + 0.6f;
                    StreetLamp(new Vector3(x, 0f, z), ground);
                }
            for (float x = -60f; x <= 90f; x += 14f)
                if (Mathf.Abs(x - PlazaCenter.x) > 5f && !OnSideStreet(x, 4f)) StreetLamp(new Vector3(x, 0f, ParkWalkZ + 0.85f), ground);
        }

        private static void StreetLamp(Vector3 foot, Transform parent)
        {
            Cylinder("Streetlamp post", foot + new Vector3(0, 1.25f, 0), new Vector3(0.08f, 1.25f, 0.08f), Navy, parent);
            Sphere("Streetlamp globe", foot + new Vector3(0, 2.55f, 0), new Vector3(0.48f, 0.48f, 0.48f), new Color(1f, 0.91f, 0.62f), parent);
        }

        private static bool NearPlaza(Vector3 p)
        {
            return Mathf.Abs(p.x - PlazaCenter.x) < 4.6f && p.z > 21f;
        }

        private static bool OnSideStreet(float x, float halfWidth)
        {
            return Mathf.Abs(x - WestStreetX) < halfWidth || Mathf.Abs(x - EastStreetX) < halfWidth;
        }

        // Wooden picket fence round a locked lot with an open gate at the front; batched into a few draw calls.
        private static void BuildLotFence(ShopRuntime shop, Transform lot)
        {
            Transform fence = new GameObject("Lot fence").transform;
            fence.SetParent(lot, false);
            Vector3 c = shop.center;
            Color wood = new Color(0.86f, 0.74f, 0.55f), rail = new Color(0.70f, 0.55f, 0.38f);
            const float halfX = 4.85f, front = -2.85f, back = 4.55f, gate = 1.3f;
            Vector3 alongX = new Vector3(0.12f, 0.84f, 0.05f), alongZ = new Vector3(0.05f, 0.84f, 0.12f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = gate; x <= halfX + 0.01f; x += 0.42f)
                    SoftCube("Fence picket", c + new Vector3(side * x, 0.42f, front), alongX, wood, fence);
                SoftCube("Fence rail", c + new Vector3(side * (gate + halfX) * 0.5f, 0.55f, front - 0.04f), new Vector3(halfX - gate + 0.1f, 0.07f, 0.04f), rail, fence);
                for (float z = front + 0.42f; z <= back + 0.01f; z += 0.42f)
                    SoftCube("Fence picket", c + new Vector3(side * halfX, 0.42f, z), alongZ, wood, fence);
                SoftCube("Fence rail", c + new Vector3(side * (halfX + 0.04f), 0.55f, (front + back) * 0.5f), new Vector3(0.04f, 0.07f, back - front), rail, fence);
            }
            for (float x = -halfX + 0.42f; x < halfX - 0.2f; x += 0.42f)
                SoftCube("Fence picket", c + new Vector3(x, 0.42f, back), alongX, wood, fence);
            SoftCube("Fence rail", c + new Vector3(0f, 0.55f, back + 0.04f), new Vector3(halfX * 2f, 0.07f, 0.04f), rail, fence);
            StaticBatchingUtility.Combine(fence.gameObject);
        }

        private static bool Contains(Rect area, Vector3 point)
        {
            return point.x >= area.xMin && point.x <= area.xMax && point.z >= area.yMin && point.z <= area.yMax;
        }

        private static float GapTo(Rect area, Vector3 point)
        {
            float dx = Mathf.Max(area.xMin - point.x, 0f, point.x - area.xMax);
            float dz = Mathf.Max(area.yMin - point.z, 0f, point.z - area.yMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
