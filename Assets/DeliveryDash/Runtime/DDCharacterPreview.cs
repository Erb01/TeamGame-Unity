using UnityEngine;
namespace DeliveryDash
{
    public sealed class DDCharacterPreview : MonoBehaviour
    {
        GameObject rig;
        DDCourierAvatar avatar;
        Camera previewCamera;
        RenderTexture texture;
        bool showing;
        int renderedCharacter = -1;
        public Texture Image { get { return texture; } }
        public void Show(bool value)
        {
            showing = value;
            if (value && rig == null) Build();
            if (rig != null) rig.SetActive(value);
        }
        void Build()
        {
            rig = new GameObject("Character dressing room");
            rig.transform.position = new Vector3(0, -5000, 0);
            GameObject model = new GameObject("Courier preview");
            model.transform.SetParent(rig.transform, false);
            avatar = model.AddComponent<DDCourierAvatar>();
            avatar.Build(model.transform);
            GameObject cameraObject = new GameObject("Preview camera");
            cameraObject.transform.SetParent(rig.transform, false);
            previewCamera = cameraObject.AddComponent<Camera>();
            previewCamera.enabled = true;
            previewCamera.cullingMask = 1 << 31;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(.035f, .065f, .10f, 1);
            previewCamera.nearClipPlane = .1f;
            previewCamera.farClipPlane = 12;
            previewCamera.fieldOfView = 31;
            cameraObject.transform.localPosition = new Vector3(2.0f, 1.45f, 3.5f);
            cameraObject.transform.LookAt(rig.transform.position + Vector3.up * .95f);
            texture = new RenderTexture(420, 500, 24);
            texture.name = "Courier dressing room";
            texture.Create();
            previewCamera.targetTexture = texture;
            var lamp = new GameObject("Preview softbox");
            lamp.transform.SetParent(rig.transform, false);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.cullingMask = 1 << 31;
            lamp.transform.localRotation = Quaternion.Euler(35, -30, 0);
        }
        void LateUpdate()
        {
            if (!showing || avatar == null || previewCamera == null) return;
            if (renderedCharacter != DDSettings.Character)
            {
                avatar.Build(avatar.transform);
                renderedCharacter = DDSettings.Character;
                foreach (Transform child in avatar.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 31;
            }
            float yaw = Mathf.Sin(Time.unscaledTime * .45f) * 28f;
            avatar.SnapFacing(yaw);
            avatar.UpdateAvatar(Quaternion.Euler(0, yaw, 0) * Vector3.forward, 0, true, false, true, Time.unscaledDeltaTime);
            // Render to the target texture through the active render pipeline.
        }
        void OnDestroy()
        {
            if (previewCamera != null) previewCamera.targetTexture = null;
            if (texture != null)
            {
                texture.Release();
                Destroy(texture);
            }
            if (rig != null) Destroy(rig);
        }
    }
}
