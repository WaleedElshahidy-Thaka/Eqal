using UnityEditor;

// Editor-only switch for testing FD-11 touch controls. Auto: the Device Simulator gets touch, the
// Game view gets the keyboard. Change it outside Play Mode: the touch HUD is set up when the scene starts.
static class InputPlatformMenu
{
    const string Root = "Tools/Glowtag/Input/";

    [MenuItem(Root + "Auto (Simulator = Touch)")] static void Auto() => InputPlatform.EditorOverride = InputPlatform.Mode.Auto;
    [MenuItem(Root + "Force Keyboard")] static void Keyboard() => InputPlatform.EditorOverride = InputPlatform.Mode.ForceKeyboard;
    [MenuItem(Root + "Force Touch")] static void Touch() => InputPlatform.EditorOverride = InputPlatform.Mode.ForceTouch;

    [MenuItem(Root + "Auto (Simulator = Touch)", true)] static bool AutoCheck() => Check(InputPlatform.Mode.Auto);
    [MenuItem(Root + "Force Keyboard", true)] static bool KeyboardCheck() => Check(InputPlatform.Mode.ForceKeyboard);
    [MenuItem(Root + "Force Touch", true)] static bool TouchCheck() => Check(InputPlatform.Mode.ForceTouch);

    static bool Check(InputPlatform.Mode mode)
    {
        Menu.SetChecked(Root + "Auto (Simulator = Touch)", InputPlatform.EditorOverride == InputPlatform.Mode.Auto);
        Menu.SetChecked(Root + "Force Keyboard", InputPlatform.EditorOverride == InputPlatform.Mode.ForceKeyboard);
        Menu.SetChecked(Root + "Force Touch", InputPlatform.EditorOverride == InputPlatform.Mode.ForceTouch);
        return true;
    }
}
