using UnityEngine;

// Closing the window (X, Alt+F4) goes back to 01 Skills instead of the desktop, like every other exit.
//
// The first close request is cancelled and GameLaunch.ReturnToLobby() starts 01 Skills; Glow Tag then closes
// itself once 01 Skills has drawn its first frame (AppHandoff). That final quit - and any quit after an exit
// button (GameLaunch.IsLeaving) - passes straight through. Without a lobby path the window just closes.
// Installs itself at startup: no scene object.
public static class WindowCloseToLobby
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (Thaka.Eqal.EqalGame.Hosted) return; // the window is the ZER01 app's
        Application.wantsToQuit -= OnWantsToQuit;
        Application.wantsToQuit += OnWantsToQuit;
    }

    static bool OnWantsToQuit()
    {
        if (GameLaunch.IsLeaving || string.IsNullOrEmpty(GameLaunch.LobbyPath)) return true;

        // Cancel this close only when 01 Skills was started. If it could not be, let this close through: a quit
        // asked for from inside this callback is ignored, and the window would stay open.
        return !GameLaunch.ReturnToLobby();
    }
}
