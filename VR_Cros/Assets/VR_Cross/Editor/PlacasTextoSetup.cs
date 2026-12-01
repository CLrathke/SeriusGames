#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Cola nas placas de sala uma textura com o numero (C2-20/C2-18/C2-19) e uma
/// faixa vermelha fina abaixo do texto. Nos dois lados da placa, para leitura
/// em qualquer direcao do corredor. Tambem cola uma folha branca na porta da
/// direita. Sem colisores e sem mexer na geometria das portas.
/// </summary>
public static class PlacasTextoSetup
{
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string TexDir = "Assets/VR_Cross/Textures/";
    const string MatDir = "Assets/VR_Cross/Materials/";

    // nome do objeto da placa -> arquivo de texto desenhado
    static readonly (string Placa, string Textura)[] Textos =
    {
        ("Placa_C2-20", "Placa_Texto_C2-20"), // primeira da esquerda
        ("Placa_C2-19", "Placa_Texto_C2-18"), // segunda da esquerda
        ("Placa_C2-18", "Placa_Texto_C2-19"), // direita
    };

    const string FolhaBranca = "Folha_Branca_Porta_02";

    [MenuItem("VR_Cross/Texto e faixa nas placas + folha branca")]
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

        Debug.Log("[PLACA-TEXTO] numeros e faixa vermelha aplicados nas 3 placas; folha branca na porta da direita");
    }

    /// <summary>Rodada completa: placas, textos e maçanetas invertidas.</summary>
    [MenuItem("VR_Cross/Rodada placas + macanetas (tudo)")]
    public static void RunTudo()
    {
        Run();
        MacanetaBolinhaSetup.Run();
    }

    /// <summary>Remove os textos, as faixas e a folha branca.</summary>
    [MenuItem("VR_Cross/Restaurar placas sem texto")]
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

        Debug.Log("[PLACA-TEXTO] textos/faixas e folha branca removidos");
    }

    /// <summary>Aplicavel dentro de AjustesFinaisSetup sem abrir/salvar cenas.</summary>
    public static void Aplicar(Transform raiz)
    {
        var todos = new[] { raiz }.Concat(raiz.GetComponentsInChildren<Transform>(true)).ToArray();
        var pai = todos.FirstOrDefault(t => t.name == "Corredor");
        if (pai == null) return;

        foreach (var spec in Textos)
        {
            // A cena nao tem as placas do prefab: cria copiando a do prefab pelo setup de placas.
            var placa = todos.FirstOrDefault(t => t != null && t.name == spec.Placa);
            if (placa == null) { Debug.LogError("[PLACA-TEXTO] placa faltando: " + spec.Placa); continue; }

            RemoveTexto(pai, placa.name);
            var mat = MaterialTexto(spec.Textura);
            if (mat == null) continue;

            // A placa e uma lamina de 0,42 m (x) por 0,28 m (y), com 0,04 m de
            // espessura em z. Os quadros ficam a 1 mm de cada face larga.
            foreach (int lado in new[] { +1, -1 })
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "Texto_" + placa.name + (lado > 0 ? "_Frente" : "_Verso");
                go.transform.SetParent(pai, false);
                var col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
                go.transform.localPosition = placa.localPosition + new Vector3(0f, 0f, lado * 0.006f);
                // O Quad primitivo do Unity tem a face voltada ao -Z. Giramos 180 graus
                // quando necessario para a face com textura olhar para fora da placa,
                // senao o URP (Cull Back) esconde o texto.
                var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                bool frenteNoZPositivo = mesh != null && mesh.normals.Length > 0 && mesh.normals[0].z > 0f;
                bool virar = (lado > 0) != frenteNoZPositivo;
                go.transform.localRotation = virar ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
                Debug.Log("[PLACA-TEXTO] " + go.name + " normalZ=" + (frenteNoZPositivo ? 1 : -1) + " girar=" + virar);
                go.transform.localScale = new Vector3(0.42f, 0.28f, 1f);
                go.GetComponent<Renderer>().sharedMaterial = mat;
                EditorUtility.SetDirty(go);
            }
        }

        // A folha branca e presa a Porta_02 por FolhaBrancaInterfoneSetup.
        // Nao recriar mais o cubo solto que aparecia como mancha no vao.
        FolhaBrancaInterfoneSetup.AplicarFolha(pai);
    }

    static Material MaterialTexto(string arquivo)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + arquivo + ".png");
        if (tex == null) { Debug.LogError("[PLACA-TEXTO] textura faltando: " + arquivo); return null; }

        string path = MatDir + "Texto_" + arquivo + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Texture");
        if (mat == null)
        {
            mat = new Material(shader);
            mat.name = "Texto_" + arquivo;
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.SetTexture("_BaseMap", tex);
        mat.SetTexture("_MainTex", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        // Duas faces: o texto continua visivel mesmo que a placa seja girada.
        mat.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    static void RemoveTexto(Transform pai, string nomePlaca)
    {
        foreach (var t in pai.GetComponentsInChildren<Transform>(true)
                     .Where(t => t.name.StartsWith("Texto_" + nomePlaca + "_", System.StringComparison.Ordinal))
                     .ToArray())
            Object.DestroyImmediate(t.gameObject);
    }

    static void Restaurar(Transform raiz)
    {
        var todos = new[] { raiz }.Concat(raiz.GetComponentsInChildren<Transform>(true)).ToArray();
        var pai = todos.FirstOrDefault(t => t.name == "Corredor");
        if (pai == null) return;

        foreach (var spec in Textos)
            RemoveTexto(pai, spec.Placa);
        foreach (var t in pai.GetComponentsInChildren<Transform>(true)
                     .Where(t => t.name == FolhaBranca).ToArray())
            Object.DestroyImmediate(t.gameObject);
    }
}
#endif
