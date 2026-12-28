using Fusion;

// Used only inside the ZER01 Android app (EqalGame.Hosted). A match names the desktop build's scene 0, the base scene.
// In the app the base scene comes from an asset pack and scene 0 is the app's own, so nothing may be loaded for it:
// the base scene is already open, and it holds no networked objects.
public class HostedSceneManager : NetworkSceneManagerDefault
{
    public override bool OnSceneInfoChanged(NetworkSceneInfo sceneInfo, NetworkSceneInfoChangeSource changeSource) => true;
}
