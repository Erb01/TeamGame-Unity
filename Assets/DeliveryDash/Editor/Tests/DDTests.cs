using NUnit.Framework;
using UnityEngine;
using CourierDash.City;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DeliveryDash.Editor
{
    // Edit Mode tests: Window > General > Test Runner > EditMode > Run All.
    // They call the real game code, not copies of it.
    public class DDTests
    {
        [Test]
        public void AllRuleChecksPass()
        {
            // 60+ checks of jumps, checkpoints, medals, deadline and delivery rules.
            DDRuleChecks.Run();
        }

        [Test]
        public void MedalBoundaries()
        {
            Assert.AreEqual(3, DDRules.Medal(75f, 75f, 105f, 150f));
            Assert.AreEqual(2, DDRules.Medal(75.01f, 75f, 105f, 150f));
            Assert.AreEqual(1, DDRules.Medal(150f, 75f, 105f, 150f));
            Assert.AreEqual(0, DDRules.Medal(151f, 75f, 105f, 150f));
        }

        [Test]
        public void CutLeavesRoofAroundTheHole()
        {
            // A 10 x 10 roof with a 2 x 2 hole in the middle: four new parts, the old roof is switched off.
            GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.name = "Roof test";
            roof.transform.localScale = new Vector3(10f, 1f, 10f);
            Bounds hole = new Bounds(Vector3.zero, new Vector3(2f, 4f, 2f));
            DDCut.CutOut(roof, hole);
            Physics.SyncTransforms();
            GameObject[] all = Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
            int parts = 0;
            foreach (GameObject go in all) if (go.name == "Roof test") { parts++; Assert.IsFalse(go.GetComponent<Collider>().bounds.Intersects(new Bounds(Vector3.zero, new Vector3(1.9f, 4f, 1.9f)))); }
            Assert.AreEqual(4, parts);
            Assert.IsFalse(roof.GetComponent<Collider>().enabled);
            foreach (GameObject go in all) if (go != null && go.name.Contains("Roof test")) Object.DestroyImmediate(go);
        }

        [Test]
        public void EveryCourierHasAModel()
        {
            for (int i = 0; i < DDCharacters.Count; i++)
                Assert.IsNotNull(Resources.Load<GameObject>("Couriers/" + DDCharacters.Model(i)), DDCharacters.Model(i));
            Assert.IsNotNull(Resources.Load<RuntimeAnimatorController>("Couriers/Courier_Male"));
            Assert.IsNotNull(Resources.Load<RuntimeAnimatorController>("Couriers/Courier_Female"));
        }

        [Test]
        public void SoftLandingGivesNoDamage()
        {
            Assert.AreEqual(0f, DDRules.LandingDamage(20f));
            Assert.Greater(DDRules.LandingDamage(30f), 0f);
            Assert.LessOrEqual(DDRules.LandingDamage(500f), 35f);
        }

        [Test]
        public void GhostPositionBetweenTwoPoints()
        {
            DDGhostData ghost = new DDGhostData();
            ghost.points.Add(Vector3.zero); ghost.yaw.Add(0f);
            ghost.points.Add(new Vector3(2f, 0f, 0f)); ghost.yaw.Add(90f);
            Vector3 position;
            float turn;
            Assert.IsTrue(ghost.Sample(0.05f, out position, out turn));
            Assert.AreEqual(1f, position.x, 0.0001f);
            Assert.AreEqual(45f, turn, 0.001f);
        }

        [Test]
        public void GhostSavesAndLoadsAsJson()
        {
            DDGhostData ghost = new DDGhostData { time = 61.5f };
            for (int i = 0; i < 10; i++) { ghost.points.Add(new Vector3(i, 1f, i * 2f)); ghost.yaw.Add(i * 10f); }
            DDGhostData copy = JsonUtility.FromJson<DDGhostData>(JsonUtility.ToJson(ghost));
            Assert.AreEqual(10, copy.points.Count);
            Assert.AreEqual(61.5f, copy.time);
            Assert.AreEqual(new Vector3(9f, 1f, 18f), copy.points[9]);
        }

        [Test]
        public void KenneyBuildingsLoad()
        {
            DDKitModel model = DDKenneyCity.Get("Commercial", "building-a");
            Assert.IsNotNull(model, "Kenney City Kit is missing in Resources/KenneyCity");
            Assert.Greater(model.bounds.size.y, 0f);
            Assert.IsNotNull(DDKenneyCity.Texture("Commercial", "colormap"));
        }

        [Test]
        public void FitStretchesModelToTheBox()
        {
            DDKitModel model = DDKenneyCity.Get("Commercial", "building-c");
            Matrix4x4 placement = DDKenneyCity.Fit(model, new Vector3(10f, 0f, 20f), new Vector3(16f, 9f, 12f), 90f);
            Bounds result = new Bounds(placement.MultiplyPoint3x4(model.bounds.min), Vector3.zero);
            result.Encapsulate(placement.MultiplyPoint3x4(model.bounds.max));
            Assert.AreEqual(16f, result.size.x, 0.01f);
            Assert.AreEqual(9f, result.size.y, 0.01f);
            Assert.AreEqual(12f, result.size.z, 0.01f);
            Assert.AreEqual(0f, result.min.y, 0.01f);
        }

#if ENABLE_INPUT_SYSTEM
        [Test]
        public void ChangedKeysNeverRepeat()
        {
            CPBindings.ResetAll();
            CPBindings.Set(CPAction.Dash, Key.Space);
            Assert.AreEqual(Key.Space, CPBindings.Get(CPAction.Dash));
            Assert.AreEqual(Key.Q, CPBindings.Get(CPAction.Jump), "jump gets the old dash key");
            CPBindings.ResetAll();
            Assert.IsTrue(CPBindings.IsDefault());
        }

        [Test]
        public void MenuKeysCannotBeTaken()
        {
            Assert.IsFalse(CPBindings.CanUse(Key.W));
            Assert.IsFalse(CPBindings.CanUse(Key.Escape));
            Assert.IsTrue(CPBindings.CanUse(Key.G));
            Assert.AreEqual("Shift", CPBindings.Label(Key.LeftShift));
            Assert.AreEqual("1", CPBindings.Label(Key.Digit1));
        }
#endif
    }
}
