#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace SeriusGames.Entrada.Editor
{
    /// <summary>Cria um perfil inicial com os mapeamentos mais comuns de IMU.</summary>
    public static class CriarPerfilEntrada
    {
        [MenuItem("SeriusGames/Criar Perfil de Entrada (IMU)")]
        public static void Run()
        {
            var perfil = ScriptableObject.CreateInstance<PerfilEntrada>();
            perfil.mapeamentos.Add(new PerfilEntrada.Mapeamento
            {
                origem = "IMU", sinal = "forward", acao = AcaoEntrada.MovimentoY,
                escala = 1f, zonaMorta = 0.15f
            });
            perfil.mapeamentos.Add(new PerfilEntrada.Mapeamento
            {
                origem = "IMU", sinal = "turn", acao = AcaoEntrada.Giro,
                escala = 1f, zonaMorta = 0.05f
            });

            const string dir = "Assets/Settings";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets", "Settings");
            string path = AssetDatabase.GenerateUniqueAssetPath(dir + "/PerfilEntrada_IMU.asset");
            AssetDatabase.CreateAsset(perfil, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = perfil;
            Debug.Log("[ENTRADA] Perfil criado em " + path);
        }
    }
}
#endif
