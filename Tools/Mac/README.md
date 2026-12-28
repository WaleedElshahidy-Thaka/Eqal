# Build the GlowTag Mac installer

Needs a Mac with Unity 6000.3.6f1, its "Mac Build Support (IL2CPP)" module, and Apple's developer tools
(`xcode-select --install` in Terminal).

1. Open the project in Unity. In **File > Build Profiles**, choose **macOS** and click **Switch Platform**.
2. Choose **Game > Build Mac Installer**. The first build compiles all shaders and can take hours. Keep the Mac
   plugged in and awake. Later builds are much quicker.
3. Finder opens on `Builds/Mac/GlowTag-Installer.pkg`. Double-click it and follow the steps.

GlowTag is installed in Applications, with a shortcut on the Desktop. It works on Intel and Apple Silicon Macs with
macOS 12 or later. Without 01 Skills the player is a guest: bot matches only.

**Sending it to another Mac:** the installer isn't signed with an Apple developer account, so macOS blocks it at first.
Try to open it once, then go to **System Settings > Privacy & Security** and click **Open Anyway**.

**If the app was built but the installer failed**, make just the installer, from the project folder:

    bash Tools/Mac/make-installer.sh Builds/Mac/GlowTag.app Builds/Mac/GlowTag-Installer.pkg
