#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Relatorio conservador: lista apenas arquivos pesados (texturas, modelos,
/// audio etc.) que nao aparecem nas dependencias das cenas. Scripts, materiais,
/// prefabs, settings, XR e documentacao nunca entram na lista.
/// </summary>
public static class RelatorioArquivosNaoUsadosSeguro
{
    static readonly HashSet<string> ExtensoesDeletaveis = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".tga", ".tif", ".tiff", ".exr", ".hdr", ".bmp", ".psd",
        ".fbx", ".obj", ".dae", ".3ds", ".blend",
        ".wav", ".mp3", ".ogg", ".aif", ".aiff", ".mp4", ".mov",
        ".pdf", ".unitypackage", ".zip", ".tar", ".gz"
    };

    [MenuItem("VR_Cross/Relatorio seguro arquivos nao usados")]
    public static void Run()
    {
        var usados = ColetarUsados();
        var todos = AssetDatabase.FindAssets("", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => !string.IsNullOrEmpty(p) && !p.EndsWith(".meta", StringComparison.Ordinal))
            .Distinct().ToList();

        var naoUsados = new List<Tuple<long, string>>();
        long total = 0;
        foreach (var p in todos)
        {
            if (usados.Contains(p)) continue;
            if (!ArquivoDeletavel(p)) continue;
            string completo = Path.Combine(Directory.GetParent(Application.dataPath).FullName, p);
            if (!File.Exists(completo)) continue;
            long tamanho = new FileInfo(completo).Length;
            naoUsados.Add(Tuple.Create(tamanho, p));
            total += tamanho;
        }
        naoUsados.Sort((a, b) => b.Item1.CompareTo(a.Item1));

        string dirLogs = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs");
        Directory.CreateDirectory(dirLogs);
        string log = Path.Combine(dirLogs, "relatorio_nao_usados_seguro.log");
        var linhas = new List<string>
        {
            "Arquivos pesados em Assets/ nao referenciados pelas cenas:",
            "Total: " + naoUsados.Count + " arquivos, " + (total / 1024 / 1024) + " MB",
            ""
        };
        foreach (var item in naoUsados) linhas.Add(item.Item1.ToString().PadLeft(12) + "  " + item.Item2);
        File.WriteAllLines(log, linhas);
        Debug.Log("[NAO-USADOS-SEGURO] " + naoUsados.Count + " arquivos, " + (total / 1024 / 1024) + " MB. Detalhes em " + log);
    }

    static HashSet<string> ColetarUsados()
    {
        var usados = new HashSet<string>(StringComparer.Ordinal);
        var cenas = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath).Where(p => !string.IsNullOrEmpty(p)).ToList();
        foreach (var cena in cenas)
        {
            usados.Add(cena);
            foreach (var dep in AssetDatabase.GetDependencies(cena, true))
                if (!string.IsNullOrEmpty(dep)) usados.Add(dep);
        }
        foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (!string.IsNullOrEmpty(p)) usados.Add(p);
        }

        var regexResources = new Regex(@"Resources\.Load(?:Async)?\s*\(\s*""([^""]+)""", RegexOptions.Compiled);
        var regexAssetPath = new Regex(@"LoadAssetAtPath\s*\(\s*""([^""]+)""", RegexOptions.Compiled);
        foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" }))
        {
            string scriptPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(scriptPath)) continue;
            string codigo;
            try { codigo = File.ReadAllText(scriptPath); }
            catch { continue; }
            foreach (Match m in regexResources.Matches(codigo))
            {
                string baseDir = "Assets/Resources";
                if (!Directory.Exists(baseDir)) continue;
                foreach (var arquivo in Directory.GetFiles(baseDir, "*", SearchOption.AllDirectories))
                {
                    string rel = arquivo.Replace("\\", "/");
                    string semExt = Path.ChangeExtension(rel, null);
                    if (semExt.EndsWith("/" + m.Groups[1].Value, StringComparison.Ordinal))
                        usados.Add(rel);
                }
            }
            foreach (Match m in regexAssetPath.Matches(codigo))
            {
                string p = m.Groups[1].Value;
                if (File.Exists(p)) usados.Add(p);
            }
        }
        return usados;
    }

    static bool ArquivoDeletavel(string p)
    {
        string ext = Path.GetExtension(p);
        if (!ExtensoesDeletaveis.Contains(ext)) return false;
        // Protecoes adicionais, mesmo que a extensao seja deletavel.
        if (p.Contains("/Settings/")) return false;
        if (p.Contains("/XR/")) return false;
        if (p.Contains("/XRI/")) return false;
        if (p.Contains("/TextMesh Pro/")) return false;
        if (p.Contains("/VR_Kit/")) return false;
        if (p.Contains("/NPC/")) return false;
        if (p.Contains("/Prefabs/")) return false;
        if (p.Contains("/Materials/")) return false;
        if (p.Contains("/Resources/")) return false;
        if (p.Contains("DefaultVolumeProfile")) return false;
        if (p.Contains("/Samples/")) return false;
        return true;
    }
}
#endif
