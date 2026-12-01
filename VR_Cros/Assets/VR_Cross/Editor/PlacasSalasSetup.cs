#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Coloca as placas de sala no concreto junto as portas: duas na esquerda
/// (uma antes e uma depois da porta dupla) e uma na direita (antes da porta).
/// As placas ficam perpendiculares a parede, avancando para o corredor e presas
/// apenas pela borda, com dois pinos pequenos. Sem texto.
/// Funciona tanto no prefab quanto na cena (que nao tem as placas do prefab).
/// </summary>
public static class PlacasSalasSetup
{
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Azul = "Assets/VR_Cross/Materials/Placa_Azul.mat";
    const string Preto = "Assets/VR_Cross/Materials/Marco_Preto.mat";

    const float YPlaca = 2.45f;
    const float XPlaca = 2.79f;   // centro: borda encostada na parede em x=±3,00
    const float XFixacao = 3.00f; // face interna do concreto onde so a borda da placa encosta
    const float Largura = 0.42f;
    const float Altura = 0.28f;
    const float Espessura = 0.01f; // chapa fina, formato quadrilatero

    // nome da placa -> lado (-1 esquerda / +1 direita) e z da porta
    static readonly (string Nome, int Lado, float Z)[] Placas =
    {
        ("Placa_C2-20", -1, 3.550f),   // concreto antes da porta dupla da esquerda
        ("Placa_C2-19", -1, 5.050f),   // concreto depois da porta dupla da esquerda
        ("Placa_C2-18", +1, 3.550f),   // concreto antes da porta da direita
    };

    // Posicao original das placas, antes de serem movidas para as portas.
    static readonly (string Nome, float X, float Z)[] Originais =
    {
        ("Placa_C2-20", -1.97f, 1.0f),
        ("Placa_C2-19", -1.97f, 7.2f),
        ("Placa_C2-18", +1.97f, 4.6f),
    };

    [MenuItem("VR_Cross/Placas de sala nas portas")]
    public static void Run()
    {
        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        Aplicar(conteudo.transform);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            Aplicar(root.transform);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[PLACA] placas de sala no concreto junto as portas, salientes ao corredor");
    }

    /// <summary>Rodada completa: chapas finas azuis e texto/faixa aplicados.</summary>
    [MenuItem("VR_Cross/Placas finas azuis + texto (tudo)")]
    public static void RunTudo()
    {
        Run();
        PlacasTextoSetup.Run();
    }

    /// <summary>Volta as placas as posicoes antigas e remove os suportes.</summary>
    [MenuItem("VR_Cross/Restaurar placas nas posicoes antigas")]
    public static void Restaurar()
    {
        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        Restaurar(conteudo.transform);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var root in cena.GetRootGameObjects())
            Restaurar(root.transform);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[PLACA] placas restauradas as posicoes originais");
    }

    /// <summary>Aplicavel dentro de AjustesFinaisSetup sem abrir/salvar cenas.</summary>
    public static void Aplicar(Transform raiz)
    {
        var todos = new[] { raiz }.Concat(raiz.GetComponentsInChildren<Transform>(true)).ToArray();
        var pai = todos.FirstOrDefault(t => t.name == "Corredor");
        if (pai == null) return; // raiz sem o corredor: nada a fazer

        var preto = AssetDatabase.LoadAssetAtPath<Material>(Preto);
        var azul = AssetDatabase.LoadAssetAtPath<Material>(Azul);

        foreach (var spec in Placas)
        {
            var placa = todos.FirstOrDefault(t => t != null && t.name == spec.Nome);
            if (placa == null) placa = CriarPlaca(pai, spec, azul);

            // Todas as tres placas ficam azuis, inclusive a que era branca.
            var renderer = placa.GetComponent<Renderer>();
            if (renderer != null && azul != null) renderer.sharedMaterial = azul;

            // Placa separada da parede/folha, com a face larga virada ao corredor.
            placa.localPosition = new Vector3(spec.Lado * XPlaca, YPlaca, spec.Z);
            // Girada 90 graus: sai da parede e fica de face para o corredor,
            // encostando apenas pela borda (lado esquerdo na parede esquerda).
            placa.localRotation = Quaternion.Euler(0f, spec.Lado < 0 ? 90f : -90f, 0f);
            placa.localScale = new Vector3(Espessura, Altura, Largura);
            EditorUtility.SetDirty(placa.gameObject);

            RemoveSuportes(pai, placa.name);
            if (preto != null) CriarSuportes(pai, spec, preto);
        }
    }

    static Transform CriarPlaca(Transform pai, (string Nome, int Lado, float Z) spec, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = spec.Nome;
        go.transform.SetParent(pai, false);
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        EditorUtility.SetDirty(go);
        return go.transform;
    }

    static void CriarSuportes(Transform pai, (string Nome, int Lado, float Z) spec, Material mat)
    {
        for (int i = 0; i < 2; i++)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Suporte_" + spec.Nome + "_" + i;
            go.transform.SetParent(pai, false);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            // Pequenos pinos so na borda fixada, sem atravessar a placa.
            go.transform.localPosition = new Vector3(
                spec.Lado * XFixacao, YPlaca + (i == 0 ? 0.09f : -0.09f), spec.Z);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(0.055f, 0.03f, 0.055f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            EditorUtility.SetDirty(go);
        }
    }

    static void RemoveSuportes(Transform pai, string nomePlaca)
    {
        foreach (var t in pai.GetComponentsInChildren<Transform>(true)
                     .Where(t => t.name.StartsWith("Suporte_" + nomePlaca + "_", System.StringComparison.Ordinal))
                     .ToArray())
            Object.DestroyImmediate(t.gameObject);
    }

    static void Restaurar(Transform raiz)
    {
        var todos = new[] { raiz }.Concat(raiz.GetComponentsInChildren<Transform>(true)).ToArray();
        var pai = todos.FirstOrDefault(t => t.name == "Corredor");
        if (pai == null) return;

        foreach (var spec in Originais)
        {
            var placa = todos.FirstOrDefault(t => t != null && t.name == spec.Nome);
            if (placa == null) continue;
            placa.localPosition = new Vector3(spec.X, YPlaca, spec.Z);
            placa.localRotation = Quaternion.identity;
            placa.localScale = new Vector3(0.04f, 0.28f, 0.42f);
            EditorUtility.SetDirty(placa.gameObject);
            RemoveSuportes(pai, placa.name);
        }
    }
}
#endif
