using UnityEngine;
namespace DeliveryDash
{
    [ExecuteAlways, RequireComponent(typeof(TextMesh))]
    public sealed class DDWorldLabel : MonoBehaviour
    {
        void OnEnable()
        {
            TextMesh text = GetComponent<TextMesh>();
#if UNITY_2022_2_OR_NEWER
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
            if (text.font != null) GetComponent<Renderer>().sharedMaterial = text.font.material;
        }
    }
}
