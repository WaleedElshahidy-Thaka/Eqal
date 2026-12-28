using UnityEngine;

// FD-11: which controls this device uses. Android = touch, everything else = keyboard.
//
// UnityEngine.Device.Application reports the SIMULATED platform inside the Device Simulator, so the
// simulator gets touch controls while the normal Game view and Windows builds stay on the keyboard.
// In the Editor, Tools > Glowtag > Input can force either one (stored per machine in EditorPrefs;
// player builds ignore it).
public static class InputPlatform
{
    public enum Mode { Auto = 0, ForceKeyboard = 1, ForceTouch = 2 }

    public const string EditorPrefKey = "Glowtag.InputPlatform.Mode";

#if UNITY_EDITOR
    static Mode? editorOverride;

    public static Mode EditorOverride
    {
        get
        {
            if (editorOverride == null) editorOverride = (Mode)UnityEditor.EditorPrefs.GetInt(EditorPrefKey, 0);
            return editorOverride.Value;
        }
        set
        {
            editorOverride = value;
            UnityEditor.EditorPrefs.SetInt(EditorPrefKey, (int)value);
        }
    }
#endif

    public static bool IsTouch
    {
        get
        {
#if UNITY_EDITOR
            switch (EditorOverride)
            {
                case Mode.ForceKeyboard: return false;
                case Mode.ForceTouch: return true;
            }
#endif
            return UnityEngine.Device.Application.platform == RuntimePlatform.Android;
        }
    }
}
