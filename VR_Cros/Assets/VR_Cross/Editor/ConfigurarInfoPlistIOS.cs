#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;

namespace VRCross.Editor
{
    /// <summary>
    /// Adiciona a descricao de uso da rede local ao Info.plist do build iOS.
    ///
    /// No iOS 14+ o sistema bloqueia UDP de rede local/broadcast ate o
    /// usuario autorizar. Sem NSLocalNetworkUsageDescription o app nem
    /// pergunta e a ponte Python parece "offline" no menu do jogo.
    /// </summary>
    public class ConfigurarInfoPlistIOS : IPostprocessBuildWithReport
    {
        public int callbackOrder { get { return 0; } }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.iOS)
                return;

            string plistPath = Path.Combine(
                report.summary.outputPath, "Info.plist");
            if (!File.Exists(plistPath)) return;

            PlistDocument plist = new PlistDocument();
            plist.ReadFromFile(plistPath);

            plist.root.SetString(
                "NSLocalNetworkUsageDescription",
                "O jogo usa a rede local para receber os comandos da cadeira "
                + "e calibrar a IMU no Mac/PC.");

            plist.WriteToFile(plistPath);
        }
    }
}
#endif
