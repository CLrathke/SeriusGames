#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using SeriusGames.Entrada;

/// <summary>
/// Cria um prefab pronto de EntradaModular no VR_Cros, com perfil, roteador e
/// adaptador IMU ja configurados. Uso: menu VR_Cross/Criar Prefab EntradaModular.
/// </summary>
public static class CriarPrefabEntradaModular
{
    const string PastaSettings = "Assets/Settings";
    const string PerfilPath = "Assets/Settings/PerfilEntrada_IMU.asset";
    const string PastaPrefabs = "Assets/VR_Cross/Prefabs";
    const string PrefabPath = "Assets/VR_Cross/Prefabs/EntradaModular.prefab";

    [MenuItem("VR_Cross/Criar Prefab EntradaModular")]
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(PastaSettings))
            AssetDatabase.CreateFolder("Assets", "Settings");
        if (!AssetDatabase.IsValidFolder(PastaPrefabs))
            AssetDatabase.CreateFolder("Assets/VR_Cross", "Prefabs");

        var perfil = AssetDatabase.LoadAssetAtPath<PerfilEntrada>(PerfilPath);
        if (perfil == null)
        {
            perfil = ScriptableObject.CreateInstance<PerfilEntrada>();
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
            AssetDatabase.CreateAsset(perfil, PerfilPath);
        }

        var go = new GameObject("EntradaModular");
        var roteador = go.AddComponent<RoteadorEntrada>();
        roteador.perfil = perfil;
        roteador.ativo = true;
        var adaptador = go.AddComponent<AdaptadorImuUdp>();
        adaptador.id = "IMU";
        adaptador.port = 5005;
        adaptador.timeout = 0.6f;
        adaptador.ativo = false;
        roteador.dispositivos.Add(adaptador);

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (prefab != null)
        {
            Selection.activeObject = prefab;
            Debug.Log("[ENTRADA] Prefab pronto criado em " + PrefabPath);
        }
        else
        {
            Debug.LogError("[ENTRADA] Falha ao criar prefab em " + PrefabPath);
        }
    }
}
#endif
