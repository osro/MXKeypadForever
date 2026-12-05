namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;

    // Links the plugin to World of Warcraft so Options+ can switch the keypad
    // to a WoW profile when the game is in front.
    public class MXKeypadForeverApplication : ClientApplication
    {
        // macOS bundle id of the WoW client (shared by all flavors, Forever included).
        protected override String GetBundleName() => "com.blizzard.worldofwarcraft";

        // Windows process names. Guess: WoW Forever's exe name isn't verified;
        // retail is Wow.exe and Classic flavors are WowClassic.exe.
        protected override String[] GetProcessNames() => new[] { "Wow", "WowClassic", "WowForever", "Wow-64" };

        public override ClientApplicationStatus GetApplicationStatus() => ClientApplicationStatus.Unknown;
    }
}
