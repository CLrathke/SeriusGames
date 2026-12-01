#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Pinta somente o tampo da mesa que o usuario colocou na cena (prefab Table 1),
/// sem mexer no material das pernas. Tambem adiciona, ao lado da mesa e encostado
/// na parede direita, um conjunto de placas azuis empilhadas/escoradas, maiores
/// que a mesa. Idempotente: reaplicar nao duplica objetos.
/// </summary>
public static class MesaTampoSetup
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Branco = "Assets/VR_Cross/Materials/Placa_Branca.mat";
    const string Azul = "Assets/VR_Cross/Materials/Placa_Azul.mat";
    const string MatTampo = "Assets/VR_Cross/Materials/Mesa_Tampo_Branco.mat";
    const string MatPernas = "Assets/VR_Cross/Materials/Mesa_Pernas_Marrom.mat";
    const string MadeiraPorta = "Assets/VR_Cross/Materials/Realistas/Madeira_Porta_HD.mat";
    const string NomeMesa = "Table 1";
    const string NomeTampo = "Mesa_Tampo_Branco";
    const string NomeGrupo = "Placas_Empilhadas_Parede_Direita";

    [MenuItem("VR_Cross/Mesa: tampo branco + placas empilhadas")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        var mesa = Resources.FindObjectsOfTypeAll<Transform>()
            .FirstOrDefault(t => t.name == NomeMesa && t.gameObject.scene.IsValid());
        if (mesa == null)
        {
            Debug.LogError("[MESA] mesa 'Table 1' nao encontrada na cena");
            return;
        }

        var filtro = mesa.GetComponent<MeshFilter>();
        var mesh = filtro != null ? filtro.sharedMesh : null;
        if (mesh == null)
        {
            Debug.LogError("[MESA] mesa sem MeshFilter");
            return;
        }
        Debug.Log("[MESA] bounds locais centro=" + mesh.bounds.center + " tamanho=" + mesh.bounds.size +
                  " subMeshes=" + mesh.subMeshCount + " posicao=" + mesa.position +
                  " rotacaoY=" + mesa.eulerAngles.y + " escala=" + mesa.localScale);

        var branco = MaterialBranco();
        if (branco == null) return;
        var azul = AssetDatabase.LoadAssetAtPath<Material>(Azul);

        Tampo(mesa, mesh.bounds, branco);
        Pilha(azul);
        Corrigir(mesa);

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[MESA] tampo branco aplicado e placas empilhadas criadas ao lado da mesa");
    }

    static Material MaterialBranco()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatTampo);
        var baseMat = AssetDatabase.LoadAssetAtPath<Material>(Branco);
        if (baseMat == null)
        {
            Debug.LogError("[MESA] material base branco faltando");
            return null;
        }
        if (mat == null)
        {
            mat = new Material(baseMat);
            mat.name = "Mesa_Tampo_Branco";
            AssetDatabase.CreateAsset(mat, MatTampo);
        }
        mat.shader = baseMat.shader;
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetColor("_EmissionColor", Color.black);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.4f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Tampo(Transform mesa, Bounds bounds, Material mat)
    {
        foreach (var t in mesa.GetComponentsInChildren<Transform>(true)
                     .Where(t => t.name == NomeTampo).ToArray())
            Object.DestroyImmediate(t.gameObject);

        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = NomeTampo;
        go.transform.SetParent(mesa, false);
        var col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);

        // Coordenadas locais da mesa: herda escala e rotacao ja aplicadas pelo usuario.
        // O cume do cubo fica 3 mm acima da superficie original, sem z-fighting.
        const float espessura = 0.03f;
        go.transform.localPosition = new Vector3(
            bounds.center.x, bounds.max.y - espessura / 2f + 0.003f, bounds.center.z);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(bounds.size.x, espessura, bounds.size.z);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        EditorUtility.SetDirty(go);
        Debug.Log("[MESA] tampo local pos=" + go.transform.localPosition +
                  " escala=" + go.transform.localScale);
    }

    static void Pilha(Material azul)
    {
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>()
                     .Where(t => t.name == NomeGrupo && t.gameObject.scene.IsValid()).ToArray())
            Object.DestroyImmediate(t.gameObject);

        if (azul == null) return;

        // Parede direita: face interna em x=3,00. As chapas encostam o topo nela.
        var grupo = new GameObject(NomeGrupo);
        grupo.transform.position = new Vector3(2.86f, 0f, 9.30f);
        grupo.transform.rotation = Quaternion.identity;

        const int quantidade = 5;
        for (int i = 0; i < quantidade; i++)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Placa_Empilhada_" + (i + 1);
            go.transform.SetParent(grupo.transform, false);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);

            // Maiores que a mesa: 1,40 m de altura por 1,05 m de largura.
            // Inclinacao Z negativa leva o topo ate perto da parede (x=3,00).
            go.transform.localPosition = new Vector3(
                i * -0.018f, 0.70f + i * 0.012f, i * 0.035f);
            go.transform.localRotation = Quaternion.Euler(0f, i * 0.6f, -8f + i * 0.4f);
            go.transform.localScale = new Vector3(0.025f, 1.40f, 1.05f);
            go.GetComponent<Renderer>().sharedMaterial = azul;
            EditorUtility.SetDirty(go);
        }
        EditorUtility.SetDirty(grupo);
    }

    /// <summary>
    /// Garante pernas uniformemente marrons (material solido, sem textura de porta),
    /// tira a mesa de dentro do piso e troca as molduras laterais brancas da porta
    /// da direita pela madeira usada no marco superior.
    /// </summary>
    [MenuItem("VR_Cross/Corrigir pernas marrons + porta direita")]
    public static void CorrigirMenu()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        var mesa = Resources.FindObjectsOfTypeAll<Transform>()
            .FirstOrDefault(t => t.name == NomeMesa && t.gameObject.scene.IsValid());
        if (mesa == null)
        {
            Debug.LogError("[MESA] mesa 'Table 1' nao encontrada na cena");
            return;
        }
        Corrigir(mesa);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
    }

    static void Corrigir(Transform mesa)
    {
        var pernas = MaterialPernas();
        if (pernas != null)
        {
            var r = mesa.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = pernas;
            Debug.Log("[MESA] pernas com material " + pernas.name);
        }

        // A mesh da mesa chegava cerca de 1 cm abaixo do piso (z-fighting na base).
        var rr = mesa.GetComponent<Renderer>();
        if (rr != null && rr.bounds.min.y < 0.005f)
        {
            float subida = 0.005f - rr.bounds.min.y;
            mesa.localPosition += Vector3.up * (subida / Mathf.Max(0.001f, mesa.lossyScale.y));
            Debug.Log("[MESA] mesa elevada " + subida.ToString("F4") + " m para fora do piso");
        }

        var madeira = AssetDatabase.LoadAssetAtPath<Material>(MadeiraPorta);
        if (madeira == null) return;
        foreach (var nome in new[] { "Porta_02_Marco_Lateral_0", "Porta_02_Marco_Lateral_1" })
        {
            var t = Resources.FindObjectsOfTypeAll<Transform>()
                .FirstOrDefault(x => x.name == nome && x.gameObject.scene.IsValid());
            var mr = t != null ? t.GetComponent<Renderer>() : null;
            if (mr == null) continue;
            Debug.Log("[PORTA] " + nome + " de " + NomeMat(mr.sharedMaterial) + " para " + madeira.name);
            mr.sharedMaterial = madeira;
            EditorUtility.SetDirty(mr.gameObject);
        }
    }

    static string NomeMat(Material m) { return m == null ? "null" : m.name; }

    static Material MaterialPernas()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPernas);
        var baseMat = AssetDatabase.LoadAssetAtPath<Material>(Branco);
        if (baseMat == null) return null;
        if (mat == null)
        {
            mat = new Material(baseMat);
            mat.name = "Mesa_Pernas_Marrom";
            AssetDatabase.CreateAsset(mat, MatPernas);
        }
        mat.shader = baseMat.shader;
        var marrom = new Color(0.34f, 0.20f, 0.11f, 1f);
        mat.SetColor("_BaseColor", marrom);
        mat.SetColor("_Color", marrom);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.35f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Remove o tampo branco e a pilha, devolvendo a mesa original.</summary>
    [MenuItem("VR_Cross/Restaurar mesa sem tampo branco")]
    public static void Restaurar()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>().ToArray())
        {
            if (!t.gameObject.scene.IsValid()) continue;
            if (t.name == NomeTampo || t.name == NomeGrupo)
                Object.DestroyImmediate(t.gameObject);
        }
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[MESA] tampo e pilha removidos");
    }
}
#endif
