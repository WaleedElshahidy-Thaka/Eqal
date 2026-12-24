using Fusion.Photon.Realtime;
using TMPro;
using UnityEngine;

// The map dropdown next to FIND MATCH. Option order = ArenaManager's arena order.
// The picked map is the one a match we host loads, and we only meet players who picked the same map.
[RequireComponent(typeof(TMP_Dropdown))]
public class MapPickerUI : MonoBehaviour
{
    TMP_Dropdown dropdown;
    string baseAppVersion;

    void Start()
    {
        dropdown = GetComponent<TMP_Dropdown>();
        baseAppVersion = PhotonAppSettings.Global.AppSettings.AppVersion;
        dropdown.onValueChanged.AddListener(Pick);
        Pick(dropdown.value);
    }

    // The settings asset keeps play-mode changes in the editor, so put it back.
    void OnDestroy()
    {
        if (dropdown != null) PhotonAppSettings.Global.AppSettings.AppVersion = baseAppVersion;
    }

    void Pick(int map)
    {
        var arenas = ArenaManager.Instance;

        // shortcut: writes ArenaManager's private defaultArena by name, replace when it gets a public setter.
        JsonUtility.FromJsonOverwrite($"{{\"defaultArena\":{map}}}", arenas);
        if (arenas.ArenaForNewMatch != map)
            Debug.LogError($"[MapPickerUI] Map {map} was not applied - was ArenaManager.defaultArena renamed, or is the map missing from its list?");

        // Photon never matches players on different app versions. The first map keeps the original version.
        int applied = arenas.ArenaForNewMatch;
        PhotonAppSettings.Global.AppSettings.AppVersion =
            applied <= 0 ? baseAppVersion : $"{baseAppVersion}_{arenas.Entry(applied).id}";
    }
}
