#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Remove duplicados acumulados por rodadas antigas na cena do corredor:
///  - mantém uma única instância do prefab Corredor (a raiz chamada "Corredor");
///  - dentro dela, deixa apenas uma folha branca e um interfone (preferindo os
///    objetos que vêm do prefab, que não podem ser apagados da instância);
///  - mantém apenas o Game_Resultado realmente ligado ao cronômetro e remove
///    Fundo/Tempo repetidos dentro dele, religando o texto se necessário.
///
/// Idempotente e seguro: pode rodar antes de qualquer outra configuração.
/// </summary>
public static class LimpezaDuplicadosCena
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string NomeCorredor = "Corredor";
    const string NomeResultado = "Game_Resultado";
    const string NomeFolha = "Folha_Branca_Porta_02";
    const string NomeInterfone = "Interfone_Porta_01";

    [MenuItem("VR_Cross/Limpeza de duplicados da cena")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        int removidos = Aplicar(cena);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();
        Debug.Log("[LIMPEZA] duplicados removidos: " + removidos);
    }

    /// <summary>Limpa a cena aberta e devolve quantos objetos foram removidos.</summary>
    public static int Aplicar(Scene cena)
    {
        int removidos = 0;
        var raizes = cena.GetRootGameObjects();

        // ---------- 1) uma única instância do Corredor ----------
        var corredores = raizes
            .Where(g => g.name == NomeCorredor || g.name.StartsWith(NomeCorredor + " ("))
            .ToList();
        var corredor = corredores.FirstOrDefault(g => g.name == NomeCorredor)
                       ?? corredores.FirstOrDefault();
        foreach (var g in corredores)
        {
            if (g == corredor) continue;
            Object.DestroyImmediate(g);
            removidos++;
        }
        if (corredor == null)
        {
            Debug.LogWarning("[LIMPEZA] instância do Corredor não encontrada");
        }
        else
        {
            // ---------- 2) folha branca e interfone únicos ----------
            var porta = Achar(corredor.transform, "Porta_02");
            removidos += Deduplicar(corredor.transform, NomeFolha, t =>
                (porta == null || t.parent == porta) &&
                MaterialDe(t) == "Placa_Branca");
            removidos += Deduplicar(corredor.transform, NomeInterfone, t =>
                MaterialDe(t, "Corpo") == "Interfone_Cinza");
        }

        // ---------- 3) um único painel de resultado ----------
        // Recalcula as raizes: a lista anterior ainda contém a instância
        // destuída, e acessar o nome de um objeto destruído lança exceção.
        raizes = cena.GetRootGameObjects();
        var cronometros = Resources.FindObjectsOfTypeAll<CorridaCronometro>()
            .Where(c => c != null && c.gameObject.scene == cena)
            .ToList();

        var canvases = raizes.Where(g => g != null && g.name == NomeResultado).ToList();
        var resultado = cronometros
            .Select(c => c.resultado)
            .FirstOrDefault(r => r != null && r.scene == cena && r.name == NomeResultado);

        if (resultado == null)
            resultado = canvases.FirstOrDefault(g =>
                g.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Tempo"));
        if (resultado == null) resultado = canvases.FirstOrDefault();

        foreach (var canvas in canvases)
        {
            if (canvas == resultado) continue;
            Object.DestroyImmediate(canvas);
            removidos++;
        }

        if (resultado != null)
        {
            removidos += DeduplicarFilho(resultado.transform, "Fundo", t => true);
            removidos += DeduplicarFilho(resultado.transform, "Tempo",
                t => t.GetComponent<TextMeshProUGUI>() != null);

            var texto = resultado.transform.Find("Tempo")?.GetComponent<TextMeshProUGUI>();
            foreach (var cron in cronometros)
            {
                if (cron.resultado != resultado)
                {
                    cron.resultado = resultado;
                    EditorUtility.SetDirty(cron);
                }
                if (cron.textoResultado == null && texto != null)
                {
                    cron.textoResultado = texto;
                    EditorUtility.SetDirty(cron);
                }
            }
        }
        else
        {
            Debug.LogWarning("[LIMPEZA] nenhum Game_Resultado encontrado");
        }

        return removidos;
    }

    /// <summary>
    /// Mantém um único objeto com o nome pedido dentro da raiz. Prefere um objeto
    /// vindo do prefab (não removível) e, depois, um que satisfaça o filtro.
    /// </summary>
    static int Deduplicar(Transform raiz, string nome, System.Func<Transform, bool> valido)
    {
        var candidatos = raiz.GetComponentsInChildren<Transform>(true)
            .Where(t => t.name == nome)
            .ToList();
        if (candidatos.Count <= 1) return 0;

        var manter = candidatos.FirstOrDefault(DoPrefab)
                     ?? candidatos.FirstOrDefault(valido)
                     ?? candidatos[0];

        int removidos = 0;
        foreach (var t in candidatos)
        {
            if (t == manter) continue;
            Object.DestroyImmediate(t.gameObject);
            removidos++;
        }
        return removidos;
    }

    /// <summary>Deduplica apenas filhos diretos com o nome informado.</summary>
    static int DeduplicarFilho(Transform pai, string nome, System.Func<Transform, bool> valido)
    {
        var candidatos = new List<Transform>();
        for (int i = 0; i < pai.childCount; i++)
        {
            var filho = pai.GetChild(i);
            if (filho.name == nome) candidatos.Add(filho);
        }
        if (candidatos.Count <= 1) return 0;

        var manter = candidatos.FirstOrDefault(valido) ?? candidatos[0];
        int removidos = 0;
        foreach (var t in candidatos)
        {
            if (t == manter) continue;
            Object.DestroyImmediate(t.gameObject);
            removidos++;
        }
        return removidos;
    }

    static bool DoPrefab(Transform t) =>
        t != null && PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) != null;

    static Transform Achar(Transform raiz, string nome) =>
        raiz.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == nome);

    static string MaterialDe(Transform t, string filho = null)
    {
        var alvo = filho == null ? t : Achar(t, filho);
        if (alvo == null) return null;
        var r = alvo.GetComponent<Renderer>();
        return r != null && r.sharedMaterial != null ? r.sharedMaterial.name : null;
    }
}
#endif
