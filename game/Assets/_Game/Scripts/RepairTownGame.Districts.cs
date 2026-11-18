using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // The district south of the main street grows with the city. The country town has a calm village green with
    // a duck pond, a playground, picnic tables and a gazebo; the harbour town a museum with columns, a statue
    // square and a sculpture garden; the metropolis luxury villas with pools and palms, a golden statue and a
    // helipad. All of it is drawn from simple shapes; the moving bits (ducks, swings, rotor) stay live.
    public sealed partial class RepairTownGame
    {
        private static readonly Vector3 DistrictCenter = new Vector3(5f, 0f, -34f);
        private readonly List<Transform> ducks = new List<Transform>();
        private readonly List<Transform> swings = new List<Transform>();
        private Transform rotor;
        private Vector3 pondCenter;

        private void BuildDistrict()
        {
            Transform still = new GameObject("District").transform;
            Transform live = new GameObject("District live").transform;
            Color lawn = cityTier == 2 ? new Color(0.46f, 0.70f, 0.47f) : new Color(0.55f, 0.72f, 0.50f);
            Color path = cityTier == 2 ? new Color(0.93f, 0.90f, 0.84f) : Pavement;
            SoftCube("District lawn", DistrictCenter + new Vector3(0f, 0.025f, 0f), new Vector3(54f, 0.03f, 17f), lawn, still);
            SoftCube("District path", DistrictCenter + new Vector3(0f, 0.045f, 0f), new Vector3(52f, 0.02f, 1.6f), path, still);
            SoftCube("District path", DistrictCenter + new Vector3(0f, 0.046f, 0f), new Vector3(1.6f, 0.02f, 16f), path, still);
            for (int i = 0; i < 10; i++)
            {
                float x = DistrictCenter.x - 24f + i * 5.3f;
                if (Mathf.Abs(x - DistrictCenter.x) < 2f) continue;
                ParkTree(new Vector3(x, 0f, DistrictCenter.z + 7.4f), 1f + (i % 3) * 0.15f, still);
                ParkTree(new Vector3(x + 2.6f, 0f, DistrictCenter.z - 7.6f), 1.1f + (i % 2) * 0.2f, still);
            }
            if (cityTier == 0) BuildVillageGreen(still, live);
            else if (cityTier == 1) BuildCultureQuarter(still, live);
            else BuildLuxuryQuarter(still, live);
            StaticBatchingUtility.Combine(still.gameObject);
        }

        private static void ParkTree(Vector3 foot, float scale, Transform parent)
        {
            Cylinder("Park tree trunk", foot + new Vector3(0f, 0.9f * scale, 0f), new Vector3(0.22f * scale, 0.9f * scale, 0.22f * scale), new Color(0.43f, 0.30f, 0.22f), parent);
            Sphere("Park tree crown", foot + new Vector3(0f, 2.3f * scale, 0f), new Vector3(2.2f, 1.9f, 2.2f) * scale, new Color(0.27f, 0.58f, 0.36f), parent);
            Sphere("Park tree crown", foot + new Vector3(0.5f * scale, 2.8f * scale, -0.3f * scale), new Vector3(1.4f, 1.2f, 1.4f) * scale, new Color(0.35f, 0.68f, 0.43f), parent);
        }

        private static void Bench(Vector3 at, float yaw, Transform parent)
        {
            PlaceSizedModel("KenneyFurniture/bench", "District bench", at + new Vector3(0f, 0.44f, 0f), new Vector3(1.35f, 0.83f, 0.62f), yaw, parent);
        }

        // ---------- country town ----------

        private void BuildVillageGreen(Transform still, Transform live)
        {
            pondCenter = DistrictCenter + new Vector3(-13f, 0f, 0.5f);
            Cylinder("Pond bank", pondCenter + new Vector3(0f, 0.04f, 0f), new Vector3(10.4f, 0.03f, 7.4f), new Color(0.78f, 0.72f, 0.58f), still);
            Cylinder("Pond water", pondCenter + new Vector3(0f, 0.06f, 0f), new Vector3(9.4f, 0.03f, 6.4f), new Color(0.42f, 0.70f, 0.85f), still);
            for (int i = 0; i < 4; i++)
            {
                Transform duck = new GameObject("Duck").transform;
                duck.SetParent(live);
                Sphere("Duck body", Vector3.zero, new Vector3(0.36f, 0.24f, 0.5f), i == 0 ? new Color(0.98f, 0.85f, 0.30f) : Color.white, duck);
                Sphere("Duck head", new Vector3(0f, 0.2f, 0.2f), new Vector3(0.2f, 0.2f, 0.2f), i == 0 ? new Color(0.98f, 0.85f, 0.30f) : new Color(0.25f, 0.55f, 0.35f), duck);
                Sphere("Duck beak", new Vector3(0f, 0.18f, 0.33f), new Vector3(0.1f, 0.05f, 0.1f), new Color(0.98f, 0.55f, 0.18f), duck);
                ducks.Add(duck);
            }
            // Playground: slide, swings and a sandpit.
            Vector3 play = DistrictCenter + new Vector3(12f, 0f, 2.5f);
            SoftCube("Playground mat", play + new Vector3(0f, 0.05f, 0f), new Vector3(9f, 0.03f, 6f), new Color(0.93f, 0.55f, 0.40f), still);
            SoftCube("Slide platform", play + new Vector3(-2.5f, 1.2f, 0f), new Vector3(1.2f, 0.12f, 1.2f), Teal, still);
            for (int leg = 0; leg < 4; leg++)
                Cylinder("Slide leg", play + new Vector3(-2.5f + (leg % 2 == 0 ? -0.5f : 0.5f), 0.6f, leg < 2 ? -0.5f : 0.5f), new Vector3(0.08f, 0.6f, 0.08f), Navy, still);
            GameObject slide = SoftCube("Slide", play + new Vector3(-0.9f, 0.65f, 0f), new Vector3(2.4f, 0.08f, 0.8f), new Color(1f, 0.78f, 0.25f), still);
            slide.transform.rotation = Quaternion.Euler(0f, 0f, -27f);
            for (int side = -1; side <= 1; side += 2)
                Cylinder("Swing frame", play + new Vector3(2.0f + side * 1.3f, 1.1f, 0f), new Vector3(0.1f, 1.1f, 0.1f), Navy, still);
            Cylinder("Swing bar", play + new Vector3(2.0f, 2.2f, 0f), new Vector3(0.08f, 1.35f, 0.08f), Navy, still).transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            for (int s = 0; s < 2; s++)
            {
                Transform swing = new GameObject("Swing").transform;
                swing.SetParent(live);
                swing.position = play + new Vector3(1.5f + s, 2.2f, 0f);
                Cylinder("Swing rope", swing.position + new Vector3(0f, -0.65f, 0f), new Vector3(0.02f, 0.65f, 0.02f), new Color(0.6f, 0.5f, 0.4f), swing);
                SoftCube("Swing seat", swing.position + new Vector3(0f, -1.3f, 0f), new Vector3(0.45f, 0.06f, 0.3f), Coral, swing);
                swings.Add(swing);
            }
            SoftCube("Sandpit", play + new Vector3(0.3f, 0.09f, 2.2f), new Vector3(2.2f, 0.1f, 1.4f), new Color(0.96f, 0.88f, 0.62f), still);
            // Picnic tables with checked cloths.
            for (int t = 0; t < 3; t++)
            {
                Vector3 at = DistrictCenter + new Vector3(-4f + t * 4.6f, 0f, -4.4f);
                SoftCube("Picnic top", at + new Vector3(0f, 0.75f, 0f), new Vector3(1.6f, 0.08f, 0.8f), new Color(0.70f, 0.50f, 0.32f), still);
                SoftCube("Picnic cloth", at + new Vector3(0f, 0.8f, 0f), new Vector3(1.3f, 0.01f, 0.7f), t % 2 == 0 ? new Color(0.90f, 0.30f, 0.30f) : new Color(0.30f, 0.55f, 0.85f), still);
                for (int side = -1; side <= 1; side += 2)
                    SoftCube("Picnic seat", at + new Vector3(0f, 0.42f, side * 0.65f), new Vector3(1.6f, 0.07f, 0.3f), new Color(0.62f, 0.44f, 0.28f), still);
                SoftCube("Picnic legs", at + new Vector3(0f, 0.38f, 0f), new Vector3(1.2f, 0.7f, 0.12f), new Color(0.55f, 0.38f, 0.24f), still);
            }
            // Gazebo with a cone roof.
            Vector3 gazebo = DistrictCenter + new Vector3(2.5f, 0f, 3.5f);
            Cylinder("Gazebo floor", gazebo + new Vector3(0f, 0.12f, 0f), new Vector3(4.2f, 0.1f, 4.2f), Cream, still);
            for (int post = 0; post < 6; post++)
            {
                float angle = post * Mathf.PI / 3f;
                Cylinder("Gazebo post", gazebo + new Vector3(Mathf.Cos(angle) * 1.8f, 1.3f, Mathf.Sin(angle) * 1.8f), new Vector3(0.12f, 1.1f, 0.12f), Cream, still);
            }
            GameObject roof = new GameObject("Gazebo roof", typeof(MeshFilter), typeof(MeshRenderer));
            roof.transform.SetParent(still);
            roof.transform.position = gazebo + new Vector3(0f, 3.0f, 0f);
            roof.transform.localScale = new Vector3(4.8f, 0.6f, 4.8f);
            roof.GetComponent<MeshFilter>().sharedMesh = StylizedGeometry.Cone();
            roof.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(new Color(0.62f, 0.30f, 0.25f));
            Bench(DistrictCenter + new Vector3(-6f, 0f, 2.2f), 180f, live);
            Bench(DistrictCenter + new Vector3(7.5f, 0f, -2.2f), 0f, live);
        }

        // ---------- harbour town ----------

        private void BuildCultureQuarter(Transform still, Transform live)
        {
            // Museum: plinth, steps, six columns, a pediment and red banners.
            Vector3 m = DistrictCenter + new Vector3(2f, 0f, 2.6f);
            Color stone = new Color(0.90f, 0.87f, 0.80f), shade = new Color(0.78f, 0.75f, 0.68f);
            SoftCube("Museum plinth", m + new Vector3(0f, 0.35f, 0f), new Vector3(15f, 0.7f, 8f), shade, still);
            for (int step = 0; step < 3; step++)
                SoftCube("Museum step", m + new Vector3(0f, 0.12f + step * 0.2f, -4.4f + step * 0.3f), new Vector3(10f, 0.22f, 0.6f), stone, still);
            SoftCube("Museum hall", m + new Vector3(0f, 3.0f, 1.0f), new Vector3(13f, 4.6f, 5.5f), stone, still);
            for (int c = 0; c < 6; c++)
                Cylinder("Museum column", m + new Vector3(-5f + c * 2f, 2.9f, -2.6f), new Vector3(0.6f, 2.2f, 0.6f), Color.white, still);
            SoftCube("Museum beam", m + new Vector3(0f, 5.3f, -1.0f), new Vector3(13.6f, 0.5f, 8.0f), stone, still);
            GableRoof(m + new Vector3(0f, 5.55f, -1.0f), new Vector3(13.4f, 2.0f, 8.0f), shade, still);
            SoftCube("Museum sign", m + new Vector3(0f, 5.3f, -5.05f), new Vector3(5f, 0.45f, 0.06f), Navy, still);
            WorldText(still, m + new Vector3(0f, 5.3f, -5.1f), T("museum"), Cream, 4.6f, 0.45f);
            for (int side = -1; side <= 1; side += 2)
                SoftCube("Museum banner", m + new Vector3(side * 6.2f, 3.4f, -2.0f), new Vector3(0.9f, 2.2f, 0.05f), new Color(0.75f, 0.18f, 0.20f), still);
            // Statue square.
            Vector3 square = DistrictCenter + new Vector3(-14f, 0f, -0.5f);
            Cylinder("Statue square", square + new Vector3(0f, 0.05f, 0f), new Vector3(8f, 0.02f, 8f), new Color(0.85f, 0.82f, 0.76f), still);
            Statue(square, new Color(0.62f, 0.64f, 0.66f), 2.0f, still, live);
            for (int b = 0; b < 4; b++) Bench(square + Quaternion.Euler(0f, b * 90f, 0f) * new Vector3(0f, 0f, 3.2f), b * 90f + 180f, live);
            // Sculpture garden: abstract shapes on plinths.
            Vector3 garden = DistrictCenter + new Vector3(16f, 0f, -0.5f);
            Color[] art = { Teal, Coral, new Color(1f, 0.78f, 0.25f), new Color(0.50f, 0.48f, 0.72f) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = garden + new Vector3((i % 2) * 5f - 2.5f, 0f, (i / 2) * 4.5f - 2.2f);
                SoftCube("Sculpture plinth", at + new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1f, 1.2f), Color.white, still);
                if (i % 2 == 0) Sphere("Sculpture", at + new Vector3(0f, 1.8f, 0f), new Vector3(1.2f, 1.6f, 0.7f), art[i], still);
                else
                {
                    GameObject cube = SoftCube("Sculpture", at + new Vector3(0f, 1.75f, 0f), new Vector3(1.0f, 1.0f, 1.0f), art[i], still);
                    cube.transform.rotation = Quaternion.Euler(35f, 45f, 0f);
                }
            }
        }

        // A frozen copy of one of the townspeople in stone or gold, on a plinth.
        private void Statue(Vector3 foot, Color material, float plinth, Transform still, Transform live)
        {
            SoftCube("Statue plinth", foot + new Vector3(0f, plinth * 0.5f, 0f), new Vector3(1.6f, plinth, 1.6f), new Color(0.80f, 0.78f, 0.72f), still);
            GameObject figure = CreatePerson("Statue", foot + new Vector3(0f, plinth, 0f), material, live, out _, out _, out _, out _, 7);
            figure.transform.localScale = Vector3.one * 1.6f;
            figure.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (Renderer part in figure.GetComponentsInChildren<Renderer>()) part.sharedMaterial = MaterialFor(material);
            Animator pose = figure.GetComponentInChildren<Animator>();
            if (pose != null) { pose.Play("Idle", 0, 0.3f); pose.Update(0f); pose.speed = 0f; }
        }

        // ---------- metropolis ----------

        private void BuildLuxuryQuarter(Transform still, Transform live)
        {
            Color white = new Color(0.97f, 0.97f, 0.95f), glass = new Color(0.45f, 0.65f, 0.80f), wood = new Color(0.72f, 0.52f, 0.34f), water = new Color(0.30f, 0.72f, 0.88f);
            for (int v = 0; v < 3; v++)
            {
                Vector3 villa = DistrictCenter + new Vector3(-17f + v * 13f, 0f, 3.6f);
                SoftCube("Villa ground floor", villa + new Vector3(0f, 1.6f, 0.6f), new Vector3(7.5f, 3.2f, 4.8f), white, still);
                SoftCube("Villa glass front", villa + new Vector3(0f, 1.5f, -1.83f), new Vector3(6.6f, 2.6f, 0.06f), glass, still);
                SoftCube("Villa upper floor", villa + new Vector3(1.4f, 4.4f, 1.2f), new Vector3(4.6f, 2.4f, 3.6f), white, still);
                SoftCube("Villa upper glass", villa + new Vector3(1.4f, 4.4f, -0.62f), new Vector3(4.0f, 1.8f, 0.06f), glass, still);
                SoftCube("Villa wood panel", villa + new Vector3(-2.6f, 1.6f, -1.86f), new Vector3(1.2f, 3.0f, 0.06f), wood, still);
                SoftCube("Pool deck", villa + new Vector3(0f, 0.06f, -4.6f), new Vector3(8f, 0.05f, 4.2f), new Color(0.88f, 0.84f, 0.76f), still);
                SoftCube("Pool water", villa + new Vector3(0f, 0.1f, -4.8f), new Vector3(5.2f, 0.04f, 2.4f), water, still);
                for (int l = 0; l < 2; l++)
                    SoftCube("Sun lounger", villa + new Vector3(-3.2f + l * 6.4f, 0.3f, -4.6f), new Vector3(0.7f, 0.18f, 1.8f), Color.white, still);
                PalmTree(villa + new Vector3(3.6f, 0f, -6.2f), still);
            }
            Vector3 square = DistrictCenter + new Vector3(4f, 0f, -3.6f);
            Cylinder("Gold square", square + new Vector3(0f, 0.05f, 0f), new Vector3(6f, 0.02f, 6f), new Color(0.92f, 0.88f, 0.80f), still);
            Statue(square, new Color(1f, 0.78f, 0.24f), 2.6f, still, live);
            // Helipad with a helicopter whose rotor turns.
            Vector3 pad = DistrictCenter + new Vector3(20f, 0f, -3.2f);
            Cylinder("Helipad", pad + new Vector3(0f, 0.06f, 0f), new Vector3(7f, 0.03f, 7f), new Color(0.30f, 0.33f, 0.36f), still);
            WorldText(still, pad + new Vector3(0f, 0.12f, 0f), "H", Color.white, 3f, 3f).transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Sphere("Helicopter body", pad + new Vector3(0f, 1.0f, 0f), new Vector3(1.6f, 1.3f, 2.6f), new Color(0.15f, 0.17f, 0.20f), live);
            SoftCube("Helicopter tail", pad + new Vector3(0f, 1.1f, 2.2f), new Vector3(0.25f, 0.25f, 2.4f), new Color(0.15f, 0.17f, 0.20f), live);
            SoftCube("Helicopter skid", pad + new Vector3(0f, 0.2f, 0f), new Vector3(1.4f, 0.06f, 2.2f), new Color(0.6f, 0.62f, 0.65f), live);
            rotor = new GameObject("Helicopter rotor").transform;
            rotor.SetParent(live);
            rotor.position = pad + new Vector3(0f, 1.8f, 0f);
            for (int blade = 0; blade < 2; blade++)
            {
                GameObject b = SoftCube("Rotor blade", rotor.position, new Vector3(5.2f, 0.04f, 0.22f), new Color(0.2f, 0.2f, 0.22f), rotor);
                b.transform.rotation = Quaternion.Euler(0f, blade * 90f, 0f);
            }
        }

        private static void PalmTree(Vector3 foot, Transform parent)
        {
            for (int s = 0; s < 5; s++)
                Cylinder("Palm trunk", foot + new Vector3(s * 0.08f, 0.45f + s * 0.9f, 0f), new Vector3(0.28f - s * 0.02f, 0.45f, 0.28f - s * 0.02f), new Color(0.62f, 0.48f, 0.32f), parent);
            for (int leaf = 0; leaf < 6; leaf++)
            {
                GameObject frond = SoftCube("Palm leaf", foot + new Vector3(0.4f, 4.6f, 0f), new Vector3(2.4f, 0.06f, 0.5f), new Color(0.25f, 0.62f, 0.32f), parent);
                frond.transform.rotation = Quaternion.Euler(0f, leaf * 60f, -18f);
                frond.transform.position = foot + new Vector3(0.4f, 4.5f, 0f) + frond.transform.right * 1.1f;
            }
        }

        private void TickDistrict(float dt)
        {
            for (int i = 0; i < ducks.Count; i++)
            {
                float angle = Time.time * 0.25f + i * Mathf.PI * 0.5f;
                Vector3 p = pondCenter + new Vector3(Mathf.Cos(angle) * (2.4f + i * 0.4f), 0.14f, Mathf.Sin(angle) * (1.4f + i * 0.2f));
                Vector3 tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                ducks[i].position = p;
                ducks[i].rotation = Quaternion.LookRotation(tangent);
            }
            for (int s = 0; s < swings.Count; s++) swings[s].localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 2.2f + s * 1.3f) * 28f, 0f, 0f);
            if (rotor != null) rotor.Rotate(0f, dt * 600f, 0f);
        }
    }
}
