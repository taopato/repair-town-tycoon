using System;
using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // The town dresses up on the phone's date: a lit tree for New Year, lanterns and a greeting banner for the two
    // feasts, red-white pennants and a big Turkish flag on 23 April and 29 October, and a snowman all winter.
    // --season newyear|ramadan|sacrifice|children|republic forces one for screenshots.
    public sealed partial class RepairTownGame
    {
        private static Mesh pennantMesh;
        private readonly List<Renderer> twinkleBulbs = new List<Renderer>();
        private Transform flagCloth;
        private float nextTwinkle;
        private int twinkleStep;

        private void BuildSeasons()
        {
            TownEvent townEvent = SeasonRules.EventOn(DateTime.Now);
            bool snowman = SeasonRules.Snowman(DateTime.Now);
            string[] args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "--season");
            if (flag >= 0 && flag + 1 < args.Length)
            {
                string wanted = args[flag + 1].ToLowerInvariant();
                townEvent = wanted == "newyear" ? TownEvent.NewYear : wanted == "ramadan" ? TownEvent.RamadanFeast : wanted == "sacrifice" ? TownEvent.SacrificeFeast
                    : wanted == "children" ? TownEvent.ChildrensDay : wanted == "republic" ? TownEvent.RepublicDay : TownEvent.None;
                snowman = wanted == "newyear";
            }
            else if (smokeMode || renderMode) { townEvent = TownEvent.None; snowman = false; }
            Transform root = new GameObject("Season decorations").transform;
            if (snowman) Snowman(PlazaCenter + new Vector3(6.1f, 0f, 0f), root);
            if (townEvent == TownEvent.None) return;
            Color[] colors = townEvent == TownEvent.NewYear ? new[] { new Color(0.86f, 0.22f, 0.24f), new Color(1f, 0.80f, 0.25f), new Color(0.22f, 0.62f, 0.38f) }
                : townEvent == TownEvent.ChildrensDay || townEvent == TownEvent.RepublicDay ? new[] { new Color(0.89f, 0.12f, 0.16f), Color.white }
                : new[] { new Color(0.22f, 0.69f, 0.67f), new Color(1f, 0.78f, 0.25f), new Color(0.93f, 0.44f, 0.33f) };
            bool lanterns = townEvent == TownEvent.RamadanFeast || townEvent == TownEvent.SacrificeFeast;
            // Strings between the lamps of the front pavement and the back lane.
            for (int i = -1; i < 3; i++) Garland(new Vector3(i * 10f, 2.35f, -5.8f), new Vector3(i * 10f + 10f, 2.35f, -5.8f), colors, lanterns, root);
            for (int i = 0; i < 2; i++) Garland(new Vector3(-11f + i * 11f, 2.35f, 7.55f), new Vector3(i * 11f, 2.35f, 7.55f), colors, lanterns, root);
            // The tree or the flag pole stands in the middle of the fountain (the spray stops for the tree).
            Vector3 landmark = PlazaCenter + new Vector3(0f, 0.5f, 0f);
            if (townEvent == TownEvent.NewYear) { NewYearTree(landmark, root); if (fountainSpray != null) fountainSpray.gameObject.SetActive(false); }
            else if (lanterns) Greeting(T("feastGreeting"), new Color(0.22f, 0.69f, 0.67f), root);
            else
            {
                FlagPole(landmark, root);
                Greeting(T(townEvent == TownEvent.ChildrensDay ? "childrensDayGreeting" : "republicGreeting"), new Color(0.89f, 0.12f, 0.16f), root);
            }
        }

        // A sagging string of pennants (or glowing lanterns) between two lamp heads.
        private void Garland(Vector3 from, Vector3 to, Color[] colors, bool lanterns, Transform parent)
        {
            int count = Mathf.Max(4, Mathf.RoundToInt(Vector3.Distance(from, to) / 0.7f));
            for (int i = 1; i < count; i++)
            {
                float t = i / (float)count;
                Vector3 p = Vector3.Lerp(from, to, t) + new Vector3(0f, -0.6f * 4f * t * (1f - t), 0f);
                Color color = colors[i % colors.Length];
                if (lanterns)
                {
                    GameObject lantern = Sphere("Feast lantern", p + new Vector3(0f, -0.15f, 0f), new Vector3(0.22f, 0.28f, 0.22f), color, parent);
                    lantern.GetComponent<Renderer>().sharedMaterial = GlowMaterial(color);
                    twinkleBulbs.Add(lantern.GetComponent<Renderer>());
                }
                else
                {
                    GameObject pennant = new GameObject("Pennant", typeof(MeshFilter), typeof(MeshRenderer));
                    pennant.transform.SetParent(parent);
                    pennant.transform.position = p;
                    pennant.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                    pennant.GetComponent<MeshFilter>().sharedMesh = PennantMesh();
                    pennant.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(color);
                }
            }
        }

        // A small double-sided triangle, 0.36 wide and 0.42 tall, hanging from its top edge.
        private static Mesh PennantMesh()
        {
            if (pennantMesh != null) return pennantMesh;
            pennantMesh = new Mesh { name = "Pennant" };
            pennantMesh.vertices = new[] { new Vector3(-0.18f, 0f, 0f), new Vector3(0.18f, 0f, 0f), new Vector3(0f, -0.42f, 0f), new Vector3(-0.18f, 0f, 0f), new Vector3(0.18f, 0f, 0f), new Vector3(0f, -0.42f, 0f) };
            pennantMesh.triangles = new[] { 0, 1, 2, 3, 5, 4 };
            pennantMesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.forward, Vector3.forward, Vector3.forward };
            pennantMesh.RecalculateBounds();
            return pennantMesh;
        }

        private void NewYearTree(Vector3 foot, Transform parent)
        {
            Color green = new Color(0.16f, 0.45f, 0.30f);
            SoftCube("New year tree trunk", foot + new Vector3(0f, 0.4f, 0f), new Vector3(0.4f, 0.8f, 0.4f), new Color(0.43f, 0.30f, 0.22f), parent);
            for (int layer = 0; layer < 3; layer++)
            {
                GameObject cone = new GameObject("New year tree", typeof(MeshFilter), typeof(MeshRenderer));
                cone.transform.SetParent(parent);
                cone.transform.position = foot + new Vector3(0f, 1.8f + layer * 1.35f, 0f);
                cone.transform.localScale = new Vector3(2.7f - layer * 0.75f, 1.0f, 2.7f - layer * 0.75f);
                cone.GetComponent<MeshFilter>().sharedMesh = StylizedGeometry.Cone();
                cone.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(green);
            }
            Color[] bulbs = { new Color(1f, 0.30f, 0.28f), new Color(1f, 0.82f, 0.30f), new Color(0.35f, 0.75f, 1f), new Color(0.95f, 0.45f, 0.85f) };
            for (int i = 0; i < 26; i++)
            {
                float h = 1.2f + (i % 13) * 0.3f;
                float radius = Mathf.Lerp(1.25f, 0.2f, (h - 1.2f) / 3.9f);
                float angle = i * 2.4f;
                GameObject bulb = Sphere("Tree light", foot + new Vector3(Mathf.Cos(angle) * radius, h, Mathf.Sin(angle) * radius), new Vector3(0.16f, 0.16f, 0.16f), bulbs[i % bulbs.Length], parent);
                bulb.GetComponent<Renderer>().sharedMaterial = GlowMaterial(bulbs[i % bulbs.Length]);
                twinkleBulbs.Add(bulb.GetComponent<Renderer>());
            }
            GameObject star = Sphere("Tree star", foot + new Vector3(0f, 5.5f, 0f), new Vector3(0.45f, 0.45f, 0.18f), new Color(1f, 0.85f, 0.3f), parent);
            star.GetComponent<Renderer>().sharedMaterial = GlowMaterial(new Color(1f, 0.85f, 0.3f));
            for (int gift = 0; gift < 3; gift++)
                SoftCube("Gift", foot + new Vector3(-0.55f + gift * 0.55f, -0.33f, 1.9f), new Vector3(0.34f, 0.34f, 0.34f), bulbs[gift], parent);
        }

        private void Snowman(Vector3 foot, Transform parent)
        {
            Color snow = new Color(0.97f, 0.98f, 1f);
            Sphere("Snowman base", foot + new Vector3(0f, 0.45f, 0f), new Vector3(0.95f, 0.85f, 0.95f), snow, parent);
            Sphere("Snowman body", foot + new Vector3(0f, 1.15f, 0f), new Vector3(0.7f, 0.65f, 0.7f), snow, parent);
            Sphere("Snowman head", foot + new Vector3(0f, 1.68f, 0f), new Vector3(0.5f, 0.48f, 0.5f), snow, parent);
            GameObject nose = new GameObject("Snowman nose", typeof(MeshFilter), typeof(MeshRenderer));
            nose.transform.SetParent(parent);
            nose.transform.position = foot + new Vector3(0f, 1.68f, -0.32f);
            nose.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            nose.transform.localScale = new Vector3(0.09f, 0.12f, 0.09f);
            nose.GetComponent<MeshFilter>().sharedMesh = StylizedGeometry.Cone();
            nose.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(new Color(0.98f, 0.55f, 0.18f));
            Cylinder("Snowman hat brim", foot + new Vector3(0f, 1.9f, 0f), new Vector3(0.5f, 0.02f, 0.5f), Navy, parent);
            Cylinder("Snowman hat", foot + new Vector3(0f, 2.06f, 0f), new Vector3(0.32f, 0.15f, 0.32f), Navy, parent);
            SoftCube("Snowman scarf", foot + new Vector3(0f, 1.45f, 0f), new Vector3(0.56f, 0.1f, 0.56f), new Color(0.86f, 0.22f, 0.24f), parent);
        }

        // Flag pole with a waving Turkish flag drawn into a texture (red field, white crescent and star).
        private void FlagPole(Vector3 foot, Transform parent)
        {
            Cylinder("Flag pole", foot + new Vector3(0f, 3.6f, 0f), new Vector3(0.12f, 3.6f, 0.12f), new Color(0.82f, 0.84f, 0.86f), parent);
            Sphere("Flag pole top", foot + new Vector3(0f, 7.25f, 0f), new Vector3(0.22f, 0.22f, 0.22f), new Color(1f, 0.82f, 0.3f), parent);
            flagCloth = new GameObject("Flag").transform;
            flagCloth.SetParent(parent);
            flagCloth.position = foot + new Vector3(0f, 6.2f, 0f);
            Material cloth = new Material(MaterialFor(Color.white)) { mainTexture = TurkishFlagTexture() };
            for (int side = 0; side < 2; side++)
            {
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(quad.GetComponent<Collider>());
                quad.name = "Flag cloth";
                quad.transform.SetParent(flagCloth, false);
                quad.transform.localPosition = new Vector3(1.25f, 0f, 0f);
                quad.transform.localRotation = Quaternion.Euler(0f, side == 0 ? 0f : 180f, 0f);
                quad.transform.localScale = new Vector3(2.4f, 1.6f, 1f);
                quad.GetComponent<Renderer>().sharedMaterial = cloth;
            }
        }

        // Proportions after the flag law: crescent and star on the hoist half of a 3:2 red field.
        private static Texture2D TurkishFlagTexture()
        {
            const int w = 192, h = 128;
            Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Turkish flag", wrapMode = TextureWrapMode.Clamp };
            Color32 red = new Color32(227, 10, 23, 255), white = new Color32(255, 255, 255, 255);
            Color32[] pixels = new Color32[w * h];
            Vector2 outer = new Vector2(h * 0.5f, h * 0.5f), inner = new Vector2(h * 0.5f + h * 0.0625f, h * 0.5f);
            Vector2 star = new Vector2(h * 0.5f + h * 0.0625f + h * 0.4f * 0.5f + h / 3f * 0.5f - h * 0.08f, h * 0.5f);
            float starRadius = h * 0.125f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                bool crescent = Vector2.Distance(p, outer) < h * 0.25f && Vector2.Distance(p, inner) >= h * 0.2f;
                pixels[y * w + x] = crescent || InStar(p - star, starRadius) ? white : red;
            }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            return texture;
        }

        // Five-pointed star with one point toward the crescent (the hoist).
        private static bool InStar(Vector2 d, float radius)
        {
            float r = d.magnitude;
            if (r > radius) return false;
            float angle = Mathf.Atan2(d.y, d.x) - Mathf.PI; // a point faces -x
            float sector = Mathf.Repeat(angle, Mathf.PI * 2f / 5f) - Mathf.PI / 5f;
            float inner = radius * 0.382f;
            // Edge of the star between a tip (angle 0) and a notch (angle ±36°).
            float edge = Mathf.Lerp(radius, inner, Mathf.Abs(sector) / (Mathf.PI / 5f));
            return r <= edge;
        }

        // Cream banner with the greeting over the park path at the plaza entrance.
        private void Greeting(string text, Color frame, Transform parent)
        {
            Vector3 centre = new Vector3(PlazaCenter.x, 3.1f, ParkWalkZ - 0.9f);
            for (int side = -1; side <= 1; side += 2)
                Cylinder("Banner pole", new Vector3(centre.x + side * 2.6f, 1.75f, centre.z), new Vector3(0.09f, 1.75f, 0.09f), frame, parent);
            SoftCube("Banner frame", centre, new Vector3(5.2f, 0.9f, 0.08f), frame, parent);
            SoftCube("Banner", centre + new Vector3(0f, 0f, -0.05f), new Vector3(4.9f, 0.7f, 0.04f), Cream, parent);
            WorldText(parent, centre + new Vector3(0f, 0f, -0.09f), text, frame, 4.6f, 0.65f);
        }

        private void TickSeasons(float dt)
        {
            TickDistrict(dt);
            if (flagCloth != null) flagCloth.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 1.3f) * 14f, Mathf.Sin(Time.time * 2.1f) * 2f);
            if (twinkleBulbs.Count == 0 || Time.time < nextTwinkle) return;
            nextTwinkle = Time.time + 0.6f;
            twinkleStep++;
            for (int i = 0; i < twinkleBulbs.Count; i++)
                twinkleBulbs[i].enabled = (i + twinkleStep) % 4 != 0;
        }
    }
}
