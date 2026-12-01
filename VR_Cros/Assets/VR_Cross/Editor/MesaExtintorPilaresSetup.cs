#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Converte os materiais importados da mesa e do extintor (Standard -> URP Lit)
/// para que as texturas aparecam com cor, e adiciona dois pilares iguais aos
/// existentes perto da cadeira, no inicio do corredor. Nenhum mesh e trocado.
/// </summary>
public static class MesaExtintorPilaresSetup
{
    const string Dest = "Assets/VR_Cross/Materials/Importados/";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    // Arquitetura 20% mais alta que no estado anterior: pilares em 2,814.
    const float H = 0.84f;
    const float AlturaPilar = 3.35f * H;
    const float YPilar = AlturaPilar / 2f;

    static readonly string[] Fontes =
    {
        "Assets/Models/Desk Table/Models/Materials/desk_table.mat",
        "Assets/Models/Desk Table/Models/Materials/desk_table1.mat",
        "Assets/Models/Desk Table/Models/Materials/desk_table2.mat",
        "Assets/AK STUDIO ART/Fire Extinguisher/Materials/Fire Extinguisher.mat"
    };

    [MenuItem("VR_Cross/Aplicar cor mesa e extintor + pilares")]
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(Dest))
        {
            if (!AssetDatabase.IsValidFolder("Assets/VR_Cross/Materials"))
                AssetDatabase.CreateFolder("Assets/VR_Cross", "Materials");
            AssetDatabase.CreateFolder("Assets/VR_Cross/Materials", "Importados");
        }

        // ---------- copias URP com as texturas de cor ----------
        var mapa = new Dictionary<string, Material>();
        var porNome = new Dictionary<string, Material>();
        foreach (var fonte in Fontes)
        {
            string nome = System.IO.Path.GetFileNameWithoutExtension(fonte) + "_URP";
            var urp = CriarURP(fonte, nome);
            if (urp == null) continue;
            mapa[fonte] = urp;
            var src = AssetDatabase.LoadAssetAtPath<Material>(fonte);
            if (src != null) porNome[src.name] = urp;
        }
        AssetDatabase.SaveAssets();

        // ---------- cena ----------
        var cena = EditorSceneManager.OpenScene(Cena);
        int trocados = 0;
        foreach (var root in cena.GetRootGameObjects())
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                bool mudou = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string caminho = AssetDatabase.GetAssetPath(mats[i]);
                    Material novo = null;
                    if (!string.IsNullOrEmpty(caminho)) mapa.TryGetValue(caminho, out novo);
                    // O material do extintor vem embutido no FBX: o caminho e
                    // do modelo, entao cai no nome do material.
                    if (novo == null) porNome.TryGetValue(mats[i].name, out novo);
                    if (novo != null)
                    {
                        mats[i] = novo;
                        mudou = true;
                    }
                }
                if (!mudou) continue;
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(r);
                trocados++;
                Debug.Log("[ME] cor aplicada: " + r.name);
            }
        }

        // ---------- dois pilares junto a cadeira ----------
        int pilares = CriarPilares();
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[ME] OK: " + trocados + " renderers com cor e " + pilares +
                  " pilares novos perto da cadeira");
    }

    static Material CriarURP(string origem, string nome)
    {
        string caminho = Dest + nome + ".mat";
        var src = AssetDatabase.LoadAssetAtPath<Material>(origem);
        if (src == null) { Debug.LogError("[ME] material faltando: " + origem); return null; }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) { Debug.LogError("[ME] shader URP Lit nao encontrado"); return null; }
            mat = new Material(shader) { name = nome };
            AssetDatabase.CreateAsset(mat, caminho);
        }

        CopiarTex(src, "_MainTex", mat, "_BaseMap");
        CopiarTex(src, "_BumpMap", mat, "_BumpMap");
        CopiarTex(src, "_OcclusionMap", mat, "_OcclusionMap");
        bool temMR = CopiarTex(src, "_MetallicGlossMap", mat, "_MetallicGlossMap");

        if (src.HasProperty("_Color")) mat.SetColor("_BaseColor", src.GetColor("_Color"));
        else if (src.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", src.GetColor("_BaseColor"));
        if (src.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", src.GetFloat("_BumpScale"));
        if (src.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", src.GetFloat("_OcclusionStrength"));

        if (temMR)
        {
            // O mapa do extintor ja vem com metalico em R e suavidade em A.
            mat.SetFloat("_Metallic", 1f);
            mat.SetFloat("_Smoothness", 1f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        else
        {
            mat.SetFloat("_Metallic", src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f);
            mat.SetFloat("_Smoothness", src.HasProperty("_Glossiness") ? src.GetFloat("_Glossiness") : 0.5f);
        }
        if (mat.GetTexture("_BumpMap") != null) mat.EnableKeyword("_NORMALMAP");
        if (mat.GetTexture("_OcclusionMap") != null) mat.EnableKeyword("_OCCLUSIONMAP");
        EditorUtility.SetDirty(mat);
        Debug.Log("[ME] " + nome + ": cor=" + (mat.GetTexture("_BaseMap") != null) +
                  " normal=" + (mat.GetTexture("_BumpMap") != null) +
                  " MR=" + temMR);
        return mat;
    }

    static bool CopiarTex(Material src, string propSrc, Material dst, string propDst)
    {
        if (!src.HasProperty(propSrc)) return false;
        var tex = src.GetTexture(propSrc);
        if (tex == null) return false;
        dst.SetTexture(propDst, tex);
        if (dst.HasProperty(propDst + "_ST"))
        {
            dst.SetTextureScale(propDst, src.GetTextureScale(propSrc));
            dst.SetTextureOffset(propDst, src.GetTextureOffset(propSrc));
        }
        return true;
    }

    static int CriarPilares()
    {
        var esq = GameObject.Find("Pilar_Esquerdo");
        var dir = GameObject.Find("Pilar_Direito");
        var cadeira = GameObject.Find("CadeiraC400");
        if (esq == null || dir == null) { Debug.LogError("[ME] pilares originais nao encontrados"); return 0; }

        float z = (cadeira != null ? cadeira.transform.position.z : 0f) + 0.6f;
        int n = 0;
        // Pilares 30% mais largos (x) e 30% mais compridos no sentido do
        // corredor (z): de 0,40 x 0,40 para 0,52 x 0,52.
        n += Dimensionar(esq);
        n += Dimensionar(dir);
        n += Posicionar(esq, "Pilar_Esquerdo_Inicio", -2.8f, z);
        n += Posicionar(dir, "Pilar_Direito_Inicio", 2.8f, z);
        return n;
    }

    static int Dimensionar(GameObject pilar)
    {
        if (pilar == null) return 0;
        pilar.transform.localScale = new Vector3(0.52f, AlturaPilar, 0.52f);
        EditorUtility.SetDirty(pilar);
        return 1;
    }

    static int Posicionar(GameObject original, string nome, float x, float z)
    {
        GameObject pilar = GameObject.Find(nome);
        if (pilar == null)
        {
            pilar = Object.Instantiate(original);
            pilar.name = nome;
        }
        pilar.transform.SetParent(null, true);
        pilar.transform.position = new Vector3(x, YPilar, z);
        pilar.transform.rotation = original.transform.rotation;
        pilar.transform.localScale = new Vector3(0.52f, AlturaPilar, 0.52f);
        EditorUtility.SetDirty(pilar);
        Debug.Log("[ME] pilar " + nome + " em " + pilar.transform.position.ToString("F2") +
                  " escala=" + pilar.transform.localScale.ToString("F2"));
        return 1;
    }
}
#endif
