using UnityEngine;

namespace DeliveryDash
{
    // Presentation only: no colliders and no changes to obstacle timing.
    public sealed class DDVisualEnhancer : MonoBehaviour
    {
        DDRun run;
        Transform beacon;
        Material beaconMaterial, skyMaterial, previousSky;
        float oldFogDensity;
        Color oldFogColor;
        FogMode oldFogMode;
        CameraClearFlags oldClearFlags;
        bool oldFog;
        Camera cameraView;
        public void Apply(DDRun owner)
        {
            run = owner;
            oldFogMode = RenderSettings.fogMode;
            oldFog = RenderSettings.fog;
            oldFogDensity = RenderSettings.fogDensity;
            oldFogColor = RenderSettings.fogColor;
            previousSky = RenderSettings.skybox;
            cameraView = Camera.main;
            if (cameraView != null) oldClearFlags = cameraView.clearFlags;
            bool night = run.mapIndex == 3;
            Color horizon = night ? new Color(.08f, .13f, .23f) : new Color(.70f, .81f, .90f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = horizon;
            RenderSettings.fogDensity = night ? .0016f : .0011f;
            Shader sky = Resources.Load<Shader>("AlmatySky");
            if (sky != null)
            {
                skyMaterial = new Material(sky);
                skyMaterial.SetColor("_Horizon", horizon);
                skyMaterial.SetColor("_Zenith", night ? new Color(.012f, .023f, .065f) : new Color(.14f, .40f, .69f));
                skyMaterial.SetFloat("_Night", night ? 1 : 0);
                RenderSettings.skybox = skyMaterial;
                if (cameraView != null) cameraView.clearFlags = CameraClearFlags.Skybox;
            }
            Shader shader = Shader.Find("DeliveryDash/CourierLit");
            if (shader == null) return;
            beaconMaterial = new Material(shader);
            beaconMaterial.color = new Color(.18f, .95f, .82f);
            beaconMaterial.SetColor("_EmissionColor", new Color(.1f, .5f, .42f));
            beacon = new GameObject("Delivery objective halo").transform;
            beacon.SetParent(transform, false);
            for (int i = 0; i < 20; i++)
            {
                float angle = i * Mathf.PI * 2 / 20;
                GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Collider collider = part.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                part.layer = 2;
                part.transform.SetParent(beacon, false);
                part.transform.localPosition = new Vector3(Mathf.Sin(angle) * 1.4f, 0, Mathf.Cos(angle) * 1.4f);
                part.transform.localRotation = Quaternion.Euler(0, i * 18, 0);
                part.transform.localScale = new Vector3(.35f, .08f, .12f);
                part.GetComponent<Renderer>().sharedMaterial = beaconMaterial;
            }
        }
        void LateUpdate()
        {
            if (beacon == null || run == null) return;
            bool show = DDSettings.HighVisuals && !run.menuOnly && run.Goal != null && (run.State == DDState.Ready || run.Reached >= run.checkpoints.Length) && run.State != DDState.Delivered && run.State != DDState.Failed;
            beacon.gameObject.SetActive(show);
            if (!show || run.Paused) return;
            beacon.position = run.Goal.position + Vector3.up * (2.6f + Mathf.Sin(Time.time * 2) * .12f);
            beacon.rotation = Quaternion.Euler(0, Time.time * 24, 0);
        }
        void OnDestroy()
        {
            RenderSettings.fogMode = oldFogMode;
            if (cameraView != null) cameraView.clearFlags = oldClearFlags;
            RenderSettings.fog = oldFog;
            RenderSettings.fogDensity = oldFogDensity;
            RenderSettings.fogColor = oldFogColor;
            if (RenderSettings.skybox == skyMaterial) RenderSettings.skybox = previousSky;
            if (beaconMaterial != null) Destroy(beaconMaterial);
            if (skyMaterial != null) Destroy(skyMaterial);
        }
    }
}
