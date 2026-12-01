#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Deixa apenas duas portas: uma dupla na parede esquerda e uma simples na
/// direita, ambas em z=4,30 (centro entre os pilares de z=0,60 e z=8,00).
/// Aproveita os modelos de porta existentes (Porta_01 e Porta_02) e remove
/// Porta_03/Porta_04.
///
/// Revisao atual: as folhas e os marcos sobem ate a face inferior do teto
/// (y=3,19) e toda a largura e aumentada em 20% (folhas, marcos laterais e
/// travessa superior). Os vidros continuam um ao lado de cada porta, aplicados
/// pelo JanelasCorredorSetup.
/// </summary>
public static class PortasCorredorSetup
{
    const string PrefabPath = "Assets/VR_Cross/Prefabs/Corredor.prefab";
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";

    // Arquitetura 20% mais alta que no estado anterior (0,70 -> 0,84).
    const float H = 0.84f;
    // Teto: face inferior em 3,19*H = 2,680.
    const float TetoInferior = 3.19f * H;
    const float CentroZ = 4.30f;
    const float ParedeX = 2.99f; // corredor 6 m: portas encostadas nas paredes
    const float FatorLargura = 1.20f;
    const float FolhaDupla = 0.42f * FatorLargura; // 0,504
    const float FolhaSimples = 0.90f * FatorLargura; // 1,08
    const float GapCentro = 0.06f; // vao entre as duas folhas da porta dupla

    /// <summary>Posicao e escala absolutas (idempotente).</summary>
    static readonly Dictionary<string, Alvo> Alvos = new Dictionary<string, Alvo>
    {
        // Porta dupla (esquerda): duas folhas com 0,06 de vao no centro.
        { "Porta_01",                 Alvo.Folha(CentroZ - GapCentro / 2f - FolhaDupla / 2f, FolhaDupla) },
        { "Porta_01_Folha_Direita",   Alvo.Folha(CentroZ + GapCentro / 2f + FolhaDupla / 2f, FolhaDupla) },
        { "Porta_01_Marco_Centro",    Alvo.Marco(CentroZ, 0.05f * FatorLargura, TetoInferior, true) },
        { "Porta_01_Marco_Lateral_0", Alvo.Marco(CentroZ - 0.49f * FatorLargura, 0.07f * FatorLargura, TetoInferior, true) },
        { "Porta_01_Marco_Lateral_1", Alvo.Marco(CentroZ + 0.49f * FatorLargura, 0.07f * FatorLargura, TetoInferior, true) },
        { "Porta_01_Marco_Topo",      Alvo.Travessa(CentroZ, 1.06f * FatorLargura) },

        // Porta simples (direita).
        { "Porta_02",                 Alvo.Folha(CentroZ, FolhaSimples) },
        { "Porta_02_Marco_Lateral_0", Alvo.Marco(CentroZ - 0.49f * FatorLargura, 0.07f * FatorLargura, TetoInferior, true) },
        { "Porta_02_Marco_Lateral_1", Alvo.Marco(CentroZ + 0.49f * FatorLargura, 0.07f * FatorLargura, TetoInferior, true) },
        { "Porta_02_Marco_Topo",      Alvo.Travessa(CentroZ, 1.06f * FatorLargura) },
    };

    class Alvo
    {
        public Vector3 Posicao;
        public Vector3 Escala;

        public static Alvo Folha(float z, float largura)
        {
            return new Alvo
            {
                Posicao = new Vector3(0f, TetoInferior / 2f, z),
                Escala = new Vector3(0.08f, TetoInferior, largura)
            };
        }

        public static Alvo Marco(float z, float largura, float altura, bool vertical)
        {
            return new Alvo
            {
                Posicao = new Vector3(0f, altura / 2f, z),
                Escala = new Vector3(0.10f, altura, largura)
            };
        }

        public static Alvo Travessa(float z, float largura)
        {
            return new Alvo
            {
                Posicao = new Vector3(0f, TetoInferior - 0.04f * H, z),
                Escala = new Vector3(0.10f, 0.08f * H, largura)
            };
        }
    }

    [MenuItem("VR_Cross/Ajustar portas e vidros")]
    public static void Run()
    {
        // Vidros ao lado das portas + vaos reais na parede (inclui subida ao teto).
        JanelasCorredorSetup.Run();

        // Portas: prefab ...
        var conteudo = PrefabUtility.LoadPrefabContents(PrefabPath);
        Aplicar(conteudo.transform);
        PrefabUtility.SaveAsPrefabAsset(conteudo, PrefabPath);
        PrefabUtility.UnloadPrefabContents(conteudo);

        // ... e cena (apenas a instancia do corredor tem as portas).
        var cena = EditorSceneManager.OpenScene(Cena);
        var corredor = cena.GetRootGameObjects()
            .Select(g => g.transform).FirstOrDefault(t => t.name == "Corredor");
        if (corredor != null) Aplicar(corredor);
        else Debug.LogError("[PORT] Corredor nao encontrado na cena");
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        Debug.Log("[PORT] OK: 2 portas em z=4,30, topo em y=" + TetoInferior.ToString("F2") +
                  " (rente ao teto), largura +20% (dupla " + (FolhaDupla * 2f + GapCentro).ToString("F3") +
                  " m, simples " + FolhaSimples.ToString("F3") + " m)");
    }

    static void Aplicar(Transform raiz)
    {
        foreach (var nome in new[] { "Porta_03", "Porta_04" })
        {
            var apagar = raiz.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == nome || t.name.StartsWith(nome + "_", StringComparison.Ordinal))
                .ToArray();
            foreach (var t in apagar) UnityEngine.Object.DestroyImmediate(t.gameObject);
            if (apagar.Length > 0) Debug.Log("[PORT] removida: " + nome + " (" + apagar.Length + " objetos)");
        }

        foreach (var kv in Alvos)
        {
            var t = Achamar(raiz, kv.Key);
            if (t == null) { Debug.LogError("[PORT] objeto faltando: " + kv.Key); continue; }
            var p = t.localPosition;
            p.x = kv.Key.StartsWith("Porta_01", StringComparison.Ordinal) ? -ParedeX : ParedeX;
            p.y = kv.Value.Posicao.y;
            p.z = kv.Value.Posicao.z;
            t.localPosition = p;
            t.localScale = kv.Value.Escala;
            EditorUtility.SetDirty(t.gameObject);
        }
    }

    static Transform Achamar(Transform raiz, string nome)
    {
        return raiz.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == nome);
    }
}
#endif
