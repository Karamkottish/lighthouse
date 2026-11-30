#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// M11: small fixes to the exported Xcode project's Info.plist so App Store Connect doesn't stop the upload with questions.
    /// - ITSAppUsesNonExemptEncryption = NO: the game uses no encryption beyond what iOS itself does (no export paperwork).
    /// Compiled only when the editor is on the iOS platform (the UnityEditor.iOS.Xcode API comes with the iOS module).
    /// </summary>
    public static class IosPostProcess
    {
        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            plist.WriteToFile(plistPath);
        }
    }
}
#endif
