#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Verificacao final com capturas e asserts numericos dos ultimos ajustes.</summary>
public static class VerificacaoFinal99
{
    const string Dir = "/Users/christianlang/VR_Cros/Logs/";

    [MenuItem("VR_Cross/Verificacao final 99%")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene("Assets/VR_Cross/Scenes/Cena_Corredor.unity");

        var porta = Ach("Porta_02");
        var mesa = Ach("Table 1");
        var tampo = Ach("Mesa_Tampo_Branco");
        int falhas = 0;

        void Check(bool ok, string msg)
        {
            Debug.Log((ok ? "[OK] " : "[FALHA] ") + msg);
            if (!ok) falhas++;
        }

        var pr = porta.GetComponent<Renderer>();
        var pm = pr.sharedMaterial;
        Check(Mathf.Abs(porta.localScale.y - 2.6796f) < 0.01f,
            "porta direita altura original=" + porta.localScale.y.ToString("F3") + " m");
        Check(Mathf.Abs(porta.localScale.z - 0.756f) < 0.01f,
            "porta direita largura=" + porta.localScale.z.ToString("F3") + " m (era 1,080; -30%)");
        Check(Mathf.Abs(porta.position.y - 1.3398f) < 0.01f,
            "porta direita base no piso (centro y=" + porta.position.y.ToString("F3") + ")");
        var topo = Ach("Porta_02_Marco_Topo");
        Check(topo != null && Mathf.Abs(topo.position.y - 2.646f) < 0.01f,
            "marco superior na altura original (y=" + (topo == null ? -1f : topo.position.y).ToString("F3") + ")");
        var grupoPlacas = Ach("Placas_Empilhadas_Parede_Direita");
        int quantas = grupoPlacas == null ? 0 : grupoPlacas.GetComponentsInChildren<Transform>(true)
            .Count(t => t.name.StartsWith("Placa_Empilhada_"));
        Check(quantas == 9, "placas azuis ao lado da mesa = " + quantas);
        Check(pm.name == "Madeira_Porta_Mate" && pm.GetFloat("_Metallic") == 0f,
            "porta direita material=" + pm.name + " metallic=" + pm.GetFloat("_Metallic") +
            " (sem reflexo cinza)");

        var mr = mesa.GetComponent<Renderer>();
        var tr = tampo.GetComponent<Renderer>();
        var mm = mr.sharedMaterial;
        var tm = tr.sharedMaterial;
        Check(mm.name == "Mesa_Pernas_Marrom" && mm.GetColor("_BaseColor").r > mm.GetColor("_BaseColor").g,
            "pernas material=" + mm.name + " cor=" + mm.GetColor("_BaseColor"));
        Check(tm.name == "Mesa_Tampo_Branco" && tm.GetColor("_BaseColor").r > 0.99f,
            "tampo material=" + tm.name + " cor=" + tm.GetColor("_BaseColor"));
        Check(mm.GetTexture("_BaseMap") == null && tm.GetTexture("_BaseMap") == null,
            "sem texturas herdadas das placas nos materiais da mesa");
        var folha = Ach("Folha_Branca_Porta_02");
        Check(folha != null && folha.parent == porta &&
              folha.GetComponent<Renderer>() != null &&
              folha.GetComponent<Renderer>().sharedMaterial != null &&
              folha.GetComponent<Renderer>().sharedMaterial.name == "Placa_Branca",
              "folha branca presa na porta direita (nao solta no vao)");

        // Forca o carregamento dos shaders antes das capturas (evita captura cinza no batchmode).
        mr.sharedMaterial = mm; pr.sharedMaterial = pm; tr.sharedMaterial = tm;

        var cam = Resources.FindObjectsOfTypeAll<Camera>().First(c => c.gameObject.scene.IsValid());

        // Diagnostico: as capturas usam um enquadramento proprio, mas a cena
        // NAO pode ser salva com esses valores. Guarda/restaura tudo que o
        // script altera (FOV, clear flags, cor e transform da camera).
        var fovOriginal = cam.fieldOfView;
        var clearOriginal = cam.clearFlags;
        var bgOriginal = cam.backgroundColor;
        var posOriginal = cam.transform.localPosition;
        var rotOriginal = cam.transform.localRotation;

        cam.fieldOfView = 62f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.1f, 0.1f, 1f);

        cam.transform.position = new Vector3(0.4f, 1.30f, 4.3f);
        cam.transform.LookAt(new Vector3(2.98f, 0.85f, 4.3f));
        var imgPorta = Captura(cam, "verificacao_porta.png");
        var corPorta = Media(imgPorta, 330, 280, 430, 480);
        Check(corPorta.r > corPorta.g && corPorta.g > corPorta.b && corPorta.r < 140,
            "captura da porta = madeira marrom " + corPorta);

        cam.transform.position = new Vector3(0.4f, 1.35f, 9.2f);
        cam.transform.LookAt(new Vector3(1.8f, 0.5f, 9.27f));
        var imgMesa = Captura(cam, "verificacao_mesa.png");
        var corPerna = Pixel(imgMesa, 220, 400);
        Check(corPerna.r > corPerna.g && corPerna.g > corPerna.b && corPerna.r < 140,
            "captura da perna da mesa = marrom " + corPerna);

        // Restaura o estado real da cena antes de salvar.
        cam.fieldOfView = fovOriginal;
        cam.clearFlags = clearOriginal;
        cam.backgroundColor = bgOriginal;
        cam.transform.localPosition = posOriginal;
        cam.transform.localRotation = rotOriginal;

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        Debug.Log(falhas == 0 ? "[VERIFICACAO] 100% OK: nenhuma falha" :
            "[VERIFICACAO] " + falhas + " falha(s)");
    }

    static Transform Ach(string nome) => Resources.FindObjectsOfTypeAll<Transform>()
        .FirstOrDefault(t => t.name == nome && t.gameObject.scene.IsValid());

    static Texture2D Captura(Camera cam, string arquivo)
    {
        const int w = 900, h = 650;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        File.WriteAllBytes(Dir + arquivo, tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        return tex;
    }

    static Color Pixel(Texture2D t, int x, int y) => t.GetPixel(x, t.height - y);

    static Color Media(Texture2D t, int x0, int y0, int x1, int y1)
    {
        int r = 0, g = 0, b = 0, n = 0;
        for (int y = y0; y <= y1; y += 4)
        for (int x = x0; x <= x1; x += 4)
        {
            var c = Pixel(t, x, y); r += (int)(c.r * 255); g += (int)(c.g * 255); b += (int)(c.b * 255); n++;
        }
        return new Color(r / (float)n / 255f, g / (float)n / 255f, b / (float)n / 255f);
    }
}
#endif
