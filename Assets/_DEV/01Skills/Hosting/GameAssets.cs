using Fusion;
using Fusion.Photon.Realtime;
using LocalizationExtras;
using Thaka.Eqal;
using UnityEngine;
using ZeroOne.LocalizationKit;

// What the game loads from code, referenced from the base scene so it comes with that scene wherever it is stored:
// the ZER01 Android app keeps the game in an asset pack, where Resources.Load finds nothing.
// Runs before everything else in the scene: labels need the text sheet as they appear.
[DefaultExecutionOrder(-1100)]
public class GameAssets : MonoBehaviour
{
    [Tooltip("The networked prefabs the code spawns, found by name.")]
    [SerializeField] NetworkObject[] prefabs = new NetworkObject[0];
    [Tooltip("The Photon App ID and region. The Android app has no App ID of its own.")]
    [SerializeField] PhotonAppSettings photon;
    [Tooltip("The game's text. In the Android app the Localization Kit's own settings name another product's sheet.")]
    [SerializeField] TextAsset sheet;
    [SerializeField] RemoteTextSettings remoteText;

    static GameAssets instance;

    public static PhotonAppSettings Photon => instance != null && instance.photon != null ? instance.photon : PhotonAppSettings.Global;

    public static TextAsset Sheet => instance != null ? instance.sheet : null;

    // Scenes without a GameAssets object still find the prefabs in Resources.
    public static NetworkObject Prefab(string prefabName)
    {
        if (instance != null)
            foreach (var prefab in instance.prefabs)
                if (prefab != null && prefab.name == prefabName) return prefab;
        return Resources.Load<NetworkObject>(prefabName);
    }

    void Awake()
    {
        instance = this;
        if (!EqalGame.Hosted) return;
        Loc.Load(sheet);
        RemoteTextSettings.Use(remoteText);
        RemoteStringsUpdater.Begin();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
