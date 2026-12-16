using UnityEngine;

namespace DeliveryDash
{
    // The courier you see in third person: an animated character from the free Quaternius pack (CC0)
    // with a delivery bag on the back. The Animator gets Speed and Grounded, so it plays
    // idle, walk, run and jump. The code still turns the body, leans it and does the flip on double jump.
    public sealed class DDCourierAvatar : MonoBehaviour
    {
        Transform visualRoot, bodyTilt, parcel;
        Animator animator;
        float facingYaw, flipAngle;
        bool visible = true, animatedThisFrame;
        readonly System.Collections.Generic.List<Material> materials = new System.Collections.Generic.List<Material>();

        int character = -1;
        Transform host;
        public int CharacterIndex { get { return character; } }

        void OnDestroy()
        {
            foreach (Material m in materials) if (m != null) Destroy(m);
        }

        void LateUpdate()
        {
            if (host != null && character != DDSettings.Character) Build(host);
            // Idle pose also when the motor does not move the courier (briefing, countdown).
            if (animator != null && !animatedThisFrame && visualRoot != null && visualRoot.gameObject.activeInHierarchy)
            {
                animator.SetFloat("Speed", 0f);
                animator.SetBool("Grounded", true);
                animator.Update(Time.unscaledDeltaTime);
            }
            animatedThisFrame = false;
        }

        public void Build(Transform motorTransform)
        {
            host = motorTransform;
            character = DDSettings.Character;
            if (visualRoot != null) { visualRoot.gameObject.SetActive(false); Destroy(visualRoot.gameObject); }
            foreach (Material m in materials) if (m != null) Destroy(m);
            materials.Clear();
            animator = null;

            visualRoot = Pivot("DD_CourierAvatar", host, Vector3.zero);
            bodyTilt = Pivot("BodyTilt", visualRoot, new Vector3(0f, 0.95f, 0f));

            GameObject prefab = Resources.Load<GameObject>("Couriers/" + DDCharacters.Model(character));
            if (prefab != null) Character(prefab);
            else Capsule();

            facingYaw = host.eulerAngles.y;
            flipAngle = 0f;
            visualRoot.rotation = Quaternion.Euler(0f, facingYaw, 0f);
            visualRoot.gameObject.SetActive(visible);
        }

        void Character(GameObject prefab)
        {
            GameObject model = Instantiate(prefab, bodyTilt);
            model.name = "Courier model";
            Transform t = model.transform;
            t.localPosition = Vector3.zero;
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);

            // Same shader as the rest of the game, the colours of the pack stay.
            Shader shader = Shader.Find("DeliveryDash/CourierLit");
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || shader == null) continue;
                    // The pack stores its colours in linear space: .gamma turns them back into normal colours.
                    Color c = mats[i].color.gamma;
                    Material m = new Material(shader) { color = new Color(Mathf.Min(1f, c.r), Mathf.Min(1f, c.g), Mathf.Min(1f, c.b), 1f) };
                    if (m.HasProperty("_Ambient")) m.SetFloat("_Ambient", 0.75f);
                    materials.Add(m);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
                if (r is SkinnedMeshRenderer) ((SkinnedMeshRenderer)r).updateWhenOffscreen = true;
            }

            // Turn the model so the toes look forward (the pack is exported looking sideways).
            Transform foot = Find(t, "Foot.L"), toe = Find(t, "Foot.L_end");
            if (foot != null && toe != null)
            {
                Vector3 f = bodyTilt.InverseTransformDirection(toe.position - foot.position);
                f.y = 0f;
                if (f.sqrMagnitude > 1e-6f) t.localRotation = Quaternion.Euler(0f, -Mathf.Round(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg / 90f) * 90f, 0f) * t.localRotation;
            }

            // 1.8 m tall, feet on the ground.
            Bounds b = Size(model);
            t.localScale *= 1.8f / Mathf.Max(0.01f, b.size.y);
            b = Size(model);
            t.position += Vector3.up * (visualRoot.position.y - b.min.y);

            animator = model.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                string controller = DDCharacters.Model(character).StartsWith("Female") ? "Couriers/Courier_Female" : "Couriers/Courier_Male";
                animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>(controller);
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.enabled = false; // updated by hand in UpdateAvatar, so it stops on pause
                animator.Update(0f);
            }

            // Thermal delivery bag on the back, the parcel sticks out of it while carrying.
            Material bag = Mat(new Color(0.95f, 0.48f, 0.16f), new Color(0.1f, 0.03f, 0f));
            Material accent = Mat(DDCharacters.Accent(character), DDCharacters.Accent(character) * 0.45f);
            Material box = Mat(new Color(0.78f, 0.6f, 0.38f), Color.black);
            Transform torso = Find(t, "Torso");
            Transform pack = Part("Delivery bag", visualRoot, new Vector3(0f, 1.28f, -0.3f), new Vector3(0.46f, 0.48f, 0.3f), bag);
            Part("Bag stripe", pack, new Vector3(0f, 0.05f, -0.52f), new Vector3(1.01f, 0.12f, 0.04f), accent);
            parcel = Part("Carried parcel", pack, new Vector3(0f, 0.62f, 0.05f), new Vector3(0.65f, 0.25f, 0.7f), box);
            if (torso != null) pack.SetParent(torso, true);
        }

        // If the model is missing: a simple capsule, so the game still works.
        void Capsule()
        {
            Material body = Mat(DDCharacters.Jacket(character), Color.black);
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(bodyTilt, false);
            go.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            go.GetComponent<Renderer>().sharedMaterial = body;
            parcel = Part("Carried parcel", bodyTilt, new Vector3(0f, 0.3f, -0.35f), new Vector3(0.35f, 0.25f, 0.3f), Mat(new Color(0.78f, 0.6f, 0.38f), Color.black));
        }

        static Bounds Size(GameObject g)
        {
            Renderer[] rs = g.GetComponentsInChildren<Renderer>(true);
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(g.transform.position, Vector3.one);
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static Transform Find(Transform parent, string name)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        Material Mat(Color color, Color emission)
        {
            Shader shader = Shader.Find("DeliveryDash/CourierLit");
            if (shader == null) shader = Shader.Find("Standard");
            Material m = new Material(shader) { color = color };
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            if (m.HasProperty("_Ambient")) m.SetFloat("_Ambient", 0.55f);
            materials.Add(m);
            return m;
        }

        static Transform Pivot(string name, Transform parent, Vector3 localPos)
        {
            Transform tf = new GameObject(name).transform;
            tf.SetParent(parent, false);
            tf.localPosition = localPos;
            return tf;
        }

        static Transform Part(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.layer = 2;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Transform tf = go.transform;
            tf.SetParent(parent, false);
            tf.localPosition = localPos;
            tf.localScale = localScale;
            return tf;
        }

        public void SetVisible(bool value)
        {
            if (visualRoot == null || visible == value) return;
            visible = value;
            visualRoot.gameObject.SetActive(value);
        }

        public void TriggerFlip()
        {
            flipAngle = 360f;
        }

        public void SnapFacing(float yaw)
        {
            facingYaw = yaw;
            flipAngle = 0f;
            if (visualRoot != null) visualRoot.rotation = Quaternion.Euler(0f, facingYaw, 0f);
        }

        public void UpdateAvatar(Vector3 moveWorldDir, float speed, bool grounded, bool dashing, bool carrying, float dt)
        {
            if (visualRoot == null) return;
            if (parcel != null && parcel.gameObject.activeSelf != carrying) parcel.gameObject.SetActive(carrying);

            // Turn smoothly to the direction the player presses.
            Vector3 flat = new Vector3(moveWorldDir.x, 0f, moveWorldDir.z);
            float turnBank = 0f;
            if (flat.sqrMagnitude > 0.002f)
            {
                float targetYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                float delta = Mathf.DeltaAngle(facingYaw, targetYaw);
                turnBank = Mathf.Clamp(-delta * 0.25f, -10f, 10f);
                facingYaw = Mathf.LerpAngle(facingYaw, targetYaw, 1f - Mathf.Exp(-(dashing ? 40f : 28f) * dt));
            }
            visualRoot.rotation = Quaternion.Euler(0f, facingYaw, 0f);

            // Front flip on double jump, small lean when running fast or dashing.
            if (flipAngle > 0.1f) flipAngle = Mathf.MoveTowards(flipAngle, 0f, dt * 880f);
            float lean = dashing ? 18f : Mathf.Clamp(speed * 0.6f, 0f, 7f);
            float flip = flipAngle > 0.1f ? 360f - flipAngle : 0f;
            bodyTilt.localRotation = Quaternion.Euler(lean + flip, 0f, turnBank);

            if (animator != null && visualRoot.gameObject.activeInHierarchy)
            {
                animator.SetFloat("Speed", grounded ? speed : 0f);
                animator.SetBool("Grounded", grounded);
                animator.Update(dt);
                animatedThisFrame = true;
            }
        }
    }
}
