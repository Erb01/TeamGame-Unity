using UnityEngine;
using UnityEngine.SceneManagement;
namespace CourierDash.City
{
    /// <summary>Optional: connects buttons of YOUR OWN menu scene to the city scene.
    /// Not needed: the city scene has its own title menu.</summary>
    public sealed class CPMenuBridge : MonoBehaviour
    {
        public string sceneName = "AlmatyCity";
        /// <summary>-1 = built-in title menu, -2 = district selection, 0+ = start that route.</summary>
        public static int RequestedRoute = -1;
        public void NewGame() { Load(0); }
        public void ContinueGame() { Load(CPProgress.LastRoute); }
        public void ChooseRoute() { Load(-2); }
        public void TitleMenu() { Load(-1); }
        void Load(int index)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            { Debug.LogError("Add " + sceneName + " to the active Build Profiles Scene List."); return; }
            RequestedRoute = index; Time.timeScale = 1; SceneManager.LoadScene(sceneName);
        }
    }
}
