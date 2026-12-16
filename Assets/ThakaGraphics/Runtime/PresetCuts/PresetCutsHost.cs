using UnityEngine;

namespace Thaka.Graphics
{
    // Rescans now and then while a preset with cuts is active, so objects spawned after the switch get the cuts too.
    [AddComponentMenu("")]
    class PresetCutsHost : MonoBehaviour
    {
        static PresetCutsHost instance;

        float elapsed;

        internal static void Begin()
        {
            if (instance != null)
                return;
            var host = new GameObject("Thaka Graphics Preset Cuts");
            DontDestroyOnLoad(host);
            host.AddComponent<PresetCutsHost>();
        }

        internal static void Stop()
        {
            if (instance != null)
                Destroy(instance.gameObject);
        }

        // Registered here rather than at creation, because a script reload in the editor clears statics and then re-enables components.
        void OnEnable() => instance = this;

        void OnDisable()
        {
            if (instance == this)
                instance = null;
        }

        void Update()
        {
            float interval = PresetCuts.RescanSeconds;
            if (interval <= 0f)
                return;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed < interval)
                return;
            elapsed = 0f;
            PresetCuts.Refresh();
        }
    }
}
