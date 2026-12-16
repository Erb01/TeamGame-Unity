using System;
using UnityEngine;

namespace DeliveryDash.Editor
{
    // No test-package dependency. Runs the production rules, not copies of them.
    public static class DDRuleChecks
    {
        static int count;
        static void Expect(bool value, string name)
        {
            count++;
            if (!value) throw new Exception(name);
        }
        public static void Run()
        {
            count = 0;
            Expect(DDRules.CanReachCheckpoint(true, false, true, 0, 0, 4), "first checkpoint accepts player without ground restriction");
            Expect(DDRules.CanReachCheckpoint(true, false, true, 3, 3, 4), "last checkpoint accepts traversal");
            Expect(!DDRules.CanReachCheckpoint(true, false, true, 2, 1, 4), "cannot skip ordered checkpoint");
            Expect(!DDRules.CanReachCheckpoint(true, false, true, 0, 1, 4), "checkpoint cannot be counted twice");
            Expect(!DDRules.CanReachCheckpoint(true, true, true, 0, 0, 4), "pause cannot award checkpoint");
            Expect(!DDRules.CanReachCheckpoint(false, false, true, 0, 0, 4), "countdown cannot award checkpoint");
            Expect(!DDRules.CanReachCheckpoint(true, false, true, 4, 4, 4), "checkpoint index is bounded");
            Expect(DDRules.RecoveryIndex(0, 4, true) == -1, "fall before checkpoint returns to depot");
            for (int reached = 1; reached <= 4; reached++)
                Expect(DDRules.RecoveryIndex(reached, 4, true) == reached - 1, "last reached checkpoint is recovery position");
            Expect(DDRules.RecoveryIndex(8, 4, true) == 3, "recovery index cannot exceed route bounds");
            Expect(DDRules.RecoveryIndex(2, 4, false) == -1, "optional no-checkpoint profile remains supported");
            Bounds gate = new Bounds(Vector3.zero, new Vector3(16, 24, 12));
            Expect(DDRules.SegmentHitsBounds(new Vector3(0, 8, -8), new Vector3(0, 8, 8), gate), "airborne dash through entire gate is detected");
            Expect(!DDRules.SegmentHitsBounds(new Vector3(9, 0, -8), new Vector3(9, 0, 8), gate), "outside-lane segment is rejected");
            Expect(!DDRules.SegmentHitsBounds(new Vector3(0, 0, -10), new Vector3(0, 0, -8), gate), "ray beyond segment is not a crossing");
            Expect(DDRules.SegmentHitsBounds(Vector3.zero, Vector3.zero, gate), "stationary player inside trigger counts");
            Expect(DDCharacters.Clamp(-1) == 0 && DDCharacters.Clamp(100) == DDCharacters.Count - 1, "invalid cosmetic selection is clamped");
            Expect(DDCharacters.Names.Length == DDCharacters.Count && DDCharacters.Descriptions.Length == DDCharacters.Count, "all cosmetic definitions complete");
            Expect(DDRules.Jump(true, .16f, true, 100f, .14f, true) == DDJumpKind.Ground, "jump from any supported position without route progress");
            Expect(DDRules.Jump(true, .16f, false, .10f, .14f, true) == DDJumpKind.Ground, "coyote jump preserves air jump");
            Expect(DDRules.Jump(true, .16f, false, .15f, .14f, true) == DDJumpKind.Air, "air jump after leaving edge");
            Expect(DDRules.Jump(true, .10f, false, 2f, .14f, true) == DDJumpKind.Air, "air jump works close to floor");
            Expect(DDRules.Jump(true, .10f, false, 2f, .14f, false) == DDJumpKind.None, "spent air jump retains pending landing request");
            Expect(DDRules.Jump(true, .01f, true, 2f, .14f, false) == DDJumpKind.Ground, "buffered press executes on landing");
            Expect(DDRules.Jump(true, -.01f, true, 0f, .14f, true) == DDJumpKind.None, "expired press cannot cause delayed jump");
            Expect(DDRules.Jump(false, .16f, true, 0f, .14f, true) == DDJumpKind.None, "holding or no press cannot auto jump");
            Expect((DDMotor.Direction(Vector2.right, 0) - Vector3.right).sqrMagnitude < .0001f, "D faces camera right");
            Expect((DDMotor.Direction(Vector2.left, 0) - Vector3.left).sqrMagnitude < .0001f, "A faces camera left");
            Expect((DDMotor.Direction(Vector2.up, 90) - Vector3.right).sqrMagnitude < .0001f, "W respects camera yaw");
            Expect(DDMotor.Direction(Vector2.one, 0).magnitude <= 1.0001f, "diagonal movement is normalized");
            Expect((DDMotor.DashHeading(Vector2.zero, 0, 90, true) - Vector3.right).sqrMagnitude < .0001f, "idle third-person dash follows courier");
            Expect((DDMotor.DashHeading(Vector2.zero, 0, 90, false) - Vector3.forward).sqrMagnitude < .0001f, "idle first-person dash follows view");
            Expect(DDRules.Medal(75, 75, 105, 150) == 3, "inclusive gold boundary");
            Expect(DDRules.Medal(75.01f, 75, 105, 150) == 2, "silver boundary");
            Expect(DDRules.Medal(105, 75, 105, 150) == 2, "inclusive silver boundary");
            Expect(DDRules.Medal(105.01f, 75, 105, 150) == 1, "bronze boundary");
            Expect(DDRules.Medal(150, 75, 105, 150) == 1, "inclusive bronze boundary");
            Expect(DDRules.Medal(151, 75, 105, 150) == 0, "successful delivery without medal");
            Expect(DDRules.Medal(float.NaN, 75, 105, 150) == 0, "reject invalid medal time");
            Expect(!DDRules.Expired(9999, 0), "Easy unlimited time");
            Expect(DDRules.Expired(180, 180), "deadline equality");
            Expect(DDRules.CanDeliver(true, true, 4, 4, 1, 75, 180), "damaged parcel may finish");
            Expect(!DDRules.CanDeliver(true, true, 3, 4, 100, 75, 180), "checkpoint skip rejected");
            Expect(!DDRules.CanDeliver(true, true, 4, 4, 0, 75, 180), "destroyed parcel rejected");
            Expect(!DDRules.CanDeliver(true, false, 4, 4, 100, 75, 180), "missing parcel rejected");
            Expect(!DDRules.CanDeliver(true, true, 4, 4, 100, 180, 180), "late delivery rejected");
            Expect(!DDRules.CanDeliver(true, true, 4, 4, 100, -1, 180), "negative time rejected");
            Expect(DDRules.LandingDamage(24) == 0 && DDRules.LandingDamage(18) == 0, "normal jumps do not damage parcel");
            Expect(DDRules.LandingDamage(30) > 0 && DDRules.LandingDamage(100) == 35, "hard landing damage capped");
            Expect(DDRules.Better(80, -1) && DDRules.Better(79, 80) && !DDRules.Better(81, 80), "best result comparison");
            Expect(!DDRules.Better(float.NaN, 80) && !DDRules.Better(-1, 80), "bad records rejected");
            Expect(Mathf.Abs(DDRules.Cycle(12, 6, 0)) < .0001f, "deterministic cycle reset");
            Vector3[] path = { Vector3.zero, new Vector3(0, 0, 6) };
            Expect(DDObstacle.SamplePath(path, 0, 3, 1) == Vector3.zero, "platform initial dwell");
            Expect(DDObstacle.SamplePath(path, 2, 3, 1) == new Vector3(0, 0, 3), "platform outward movement");
            Expect(DDObstacle.SamplePath(path, 3.5f, 3, 1) == path[1], "platform far dwell");
            Expect(DDObstacle.SamplePath(path, 5, 3, 1) == new Vector3(0, 0, 3), "platform return movement");
            Expect(DDObstacle.SamplePath(path, 6, 3, 1) == Vector3.zero, "platform reset is repeatable");
            // Unique keys; the player's real records/settings are never deleted.
            string id = "validation_" + Guid.NewGuid().ToString("N");
            try
            {
                DDRecords.Save(id, DDDifficulty.Normal, 80, 3, 65, 1);
                DDRecords.Save(id, DDDifficulty.Normal, 95, 2, 100, 0);
                DDRecords.Save(id, DDDifficulty.Hard, 70, 2, 90, 0);
                Expect(DDRecords.Time(id, DDDifficulty.Normal) == 80, "slower run cannot overwrite record");
                Expect(DDRecords.Integrity(id, DDDifficulty.Normal) == 65, "integrity stays tied to fastest run");
                Expect(DDRecords.Medal(id, DDDifficulty.Normal) == 3, "medal independent of integrity");
                Expect(DDRecords.Time(id, DDDifficulty.Hard) == 70 && DDRecords.Time(id, DDDifficulty.Easy) == -1, "difficulty isolation");
                Expect(DDRecords.Time(id + "_other", DDDifficulty.Normal) == -1, "map isolation");
            }
            finally
            {
                foreach (DDDifficulty d in Enum.GetValues(typeof(DDDifficulty)))
                    foreach (string suffix in new[] { ".Time", ".Integrity", ".Falls", ".Medal" })
                        PlayerPrefs.DeleteKey("DeliveryDash.v7.Record." + id + "." + d + suffix);
                PlayerPrefs.Save();
            }
            Debug.Log("Delivery Dash: " + count + " production-rule checks passed.");
        }
    }
}
