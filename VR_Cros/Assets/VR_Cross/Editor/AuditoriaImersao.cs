#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Auditoria visual somente leitura da imersao: renderiza a cena pela camera
/// sentada em tres angulos (reto, -12 graus e -25 graus), mede a presenca do
/// cone laranja e da faixa branca e grava os PNGs em Logs/.
/// Nao altera nem salva a cena.
/// </summary>
public static class AuditoriaImersao
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Dir = "/Users/christianlang/VR_Cros/Logs/";

    [MenuItem("VR_Cross/Auditoria de imersao (capturas)")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(Cena);
        var cam = Resources.FindObjectsOfTypeAll<Camera>()
            .FirstOrDefault(c => c.name == "Main Camera" && c.gameObject.scene.IsValid());
        var cone = Resources.FindObjectsOfTypeAll<Transform>()
            .FirstOrDefault(t => t.name == "Traffic_Cone" && t.gameObject.scene.IsValid());
        var faixa = Resources.FindObjectsOfTypeAll<Transform>()
            .FirstOrDefault(t => t.name == "Faixa_Partida_Branca" && t.gameObject.scene.IsValid());
        var linhas = new List<string>();

        void Log(string s) { linhas.Add(s); Debug.Log("[IMERSAO] " + s); }

        if (cam == null) { Log("[FALHA] Main Camera ausente"); Salvar(linhas); return; }

        var pos = cam.transform.localPosition;
        var rot = cam.transform.localRotation;
        var fov = cam.fieldOfView;
        var clear = cam.clearFlags;
        try
        {
            cam.fieldOfView = 90f;
            cam.clearFlags = CameraClearFlags.Skybox;

            Log("camera mundo=" + cam.transform.position.ToString("F3") +
                " fov=" + cam.fieldOfView.ToString("F1"));

            if (cone != null)
            {
                var v = cam.WorldToViewportPoint(cone.position + Vector3.up * 0.45f);
                Log("cone viewport=" + v.ToString("F3") +
                    " (visivel=" + (v.z > 0 && v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1) + ")");
                if (BboxCone(cam, cone, 1280, 720, out var mn, out var mx))
                    Log("cone bbox na tela (olhar reto)=" + mn + " .. " + mx);
            }
            if (faixa != null)
            {
                var v = cam.WorldToViewportPoint(faixa.position + Vector3.up * 0.02f);
                Log("faixa viewport=" + v.ToString("F3") +
                    " (visivel=" + (v.z > 0 && v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1) + ")");
            }

            // O primeiro Camera.Render() em batchmode ainda esquenta os
            // shaders/probes do URP e sai escuro: descarte essa primeira passagem.
            Capturar(cam, rot, 0f, "immersao_warmup.png", linhas, cone, false);
            File.Delete(Dir + "immersao_warmup.png");

            // Em Unity, rotacao X positiva inclina a camera para baixo.
            Capturar(cam, rot, 0f, "immersao_olhar_reto.png", linhas, cone);
            Capturar(cam, rot, 12f, "immersao_olhar_baixo_12.png", linhas, cone);
            Capturar(cam, rot, 25f, "immersao_olhar_baixo_25.png", linhas, cone);
        }
        finally
        {
            cam.transform.localPosition = pos;
            cam.transform.localRotation = rot;
            cam.fieldOfView = fov;
            cam.clearFlags = clear;
        }
        Salvar(linhas);
    }

    /// <summary>Projeta o cone usando a rotacao atual da camera (cada captura tem a sua).</summary>
    static bool BboxCone(Camera cam, Transform cone, int w, int h,
                         out Vector2Int min, out Vector2Int max)
    {
        min = default; max = default;
        var r = cone.GetComponent<Renderer>();
        if (r == null) return false;
        var b = r.bounds;
        min = new Vector2Int(int.MaxValue, int.MaxValue);
        max = new Vector2Int(int.MinValue, int.MinValue);
        bool visivel = false;
        foreach (var c in new[] {
            new Vector3(b.min.x,b.min.y,b.min.z), new Vector3(b.max.x,b.max.y,b.max.z),
            new Vector3(b.min.x,b.max.y,b.min.z), new Vector3(b.max.x,b.min.y,b.max.z),
            new Vector3(b.min.x,b.min.y,b.max.z), new Vector3(b.max.x,b.max.y,b.min.z),
            new Vector3(b.min.x,b.max.y,b.max.z), new Vector3(b.max.x,b.min.y,b.min.z) })
        {
            var p = cam.WorldToViewportPoint(c);
            if (p.z <= 0) continue;
            visivel = true;
            min.x = Mathf.Min(min.x, Mathf.RoundToInt(p.x * w));
            max.x = Mathf.Max(max.x, Mathf.RoundToInt(p.x * w));
            min.y = Mathf.Min(min.y, Mathf.RoundToInt((1f - p.y) * h));
            max.y = Mathf.Max(max.y, Mathf.RoundToInt((1f - p.y) * h));
        }
        return visivel;
    }

    static void Capturar(Camera cam, Quaternion rotBase, float pitch, string arquivo,
                         List<string> linhas, Transform cone, bool registrar = true)
    {
        const int w = 1280, h = 720;
        cam.transform.localRotation = rotBase * Quaternion.Euler(pitch, 0f, 0f);
        Vector2Int bboxMin = default, bboxMax = default;
        bool temCone = cone != null && BboxCone(cam, cone, w, h, out bboxMin, out bboxMax);
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Dir + arquivo, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);

        int laranja = 0, branco = 0, muitoClaro = 0, amostras = 0;
        long lum = 0;
        for (int y = 0; y < h; y += 3)
        for (int x = 0; x < w; x += 3)
        {
            var c = tex.GetPixel(x, h - 1 - y);
            amostras++;
            lum += (long)(c.r * 255 * 0.2126f + c.g * 255 * 0.7152f + c.b * 255 * 0.0722f);
            if (c.r > 0.38f && c.r > c.g * 1.5f && c.g > 0.10f && c.b < c.g * 0.9f) laranja++;
            if (c.r > 0.72f && c.g > 0.72f && c.b > 0.70f) branco++;
            if (c.r > 0.95f && c.g > 0.95f && c.b > 0.95f) muitoClaro++;
        }
        if (registrar)
        {
            linhas.Add(arquivo + ": laranja=" + laranja + " branco=" + branco +
                       " muitoClaro=" + muitoClaro + " luminanciaMedia=" +
                       (lum / (float)amostras).ToString("F1"));
            if (temCone)
            {
                double cr = 0, cg = 0, cb = 0; int n = 0, maxR = 0;
                for (int y = Mathf.Max(0, bboxMin.y); y <= Mathf.Min(h - 1, bboxMax.y); y++)
                for (int x = Mathf.Max(0, bboxMin.x); x <= Mathf.Min(w - 1, bboxMax.x); x++)
                {
                    var c = tex.GetPixel(x, h - 1 - y);
                    cr += c.r; cg += c.g; cb += c.b; n++;
                    maxR = Mathf.Max(maxR, (int)(c.r * 255));
                }
                linhas.Add("  cone na area projetada: R=" + (cr / n).ToString("F3") +
                           " G=" + (cg / n).ToString("F3") + " B=" + (cb / n).ToString("F3") +
                           " Rmax=" + maxR + " px=" + n);
            }
        }
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static void Salvar(List<string> linhas) => File.WriteAllLines(Dir + "auditoria_immersao.log", linhas);
}
#endif
