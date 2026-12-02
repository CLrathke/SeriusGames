#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Valida a faixa guia contínua e a métrica de controle:
///  - largura estreita o suficiente para caber entre as rodas;
///  - laço que contorna o cone com folga de manobra;
///  - traçado dentro do corredor;
///  - cálculo do desvio/equilíbrio e da pontuação.
/// </summary>
public static class VerificacaoFaixaControle
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Dir = "/Users/christianlang/VR_Cros/Logs/";

    [MenuItem("VR_Cross/Verificacao faixa continua + controle")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        var linhas = new List<string>();
        int falhas = 0;

        void Check(bool ok, string msg)
        {
            var linha = (ok ? "[OK] " : "[FALHA] ") + msg;
            linhas.Add(linha);
            Debug.Log(linha);
            if (!ok) falhas++;
        }

        var tudo = cena.GetRootGameObjects()
            .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
        var faixa = tudo.FirstOrDefault(t => t.name == "Faixa_Guia_Continua");
        var cone = tudo.FirstOrDefault(t => t.name == "Traffic_Cone");
        var rig = tudo.FirstOrDefault(t => t.name == "XR Origin (VR)");
        var cron = tudo.Select(t => t.GetComponent<CorridaCronometro>())
                       .FirstOrDefault(c => c != null);
        var avaliador = tudo.Select(t => t.GetComponent<AvaliadorControleFaixa>())
                            .FirstOrDefault(a => a != null);
        var controlador = faixa != null ? faixa.GetComponent<FaixaGuiaController>() : null;

        Check(faixa != null && controlador != null, "faixa guia presente na cena");
        Check(cone != null && rig != null && cron != null, "cone, XR Origin e cronometro presentes");
        Check(avaliador != null, "avaliador de controle presente");
        if (faixa == null || controlador == null || cone == null || rig == null || cron == null)
        {
            linhas.Add("[VERIFICACAO] " + falhas + " falha(s) - validacao abortada");
            File.WriteAllLines(Dir + "verificacao_faixa_controle.log", linhas);
            return;
        }

        // Garante o traçado calculado mesmo se o Awake do ExecuteAlways ainda
        // não tiver rodado ao abrir a cena em batchmode.
        controlador.ConstruirCaminho();

        // ----- geometria visual -----
        var filtro = faixa.GetComponent<MeshFilter>();
        var renderer = faixa.GetComponent<MeshRenderer>();
        Check(filtro != null && filtro.sharedMesh != null && filtro.sharedMesh.vertexCount > 100,
            "malha única da faixa gerada (" + (filtro != null && filtro.sharedMesh != null
                ? filtro.sharedMesh.vertexCount + " vertices" : "ausente") + ")");
        Check(faixa.GetComponent<Collider>() == null, "faixa sem colisor (não interfere na física)");
        Check(renderer != null && renderer.sharedMaterial != null &&
              renderer.sharedMaterial.name == "Faixa_Guia_Continua",
            "material da faixa aplicado");
        Check(Mathf.Abs(controlador.LarguraFaixa - FaixaGuiaSetup.Largura) < 0.001f &&
              controlador.LarguraFaixa >= 0.10f && controlador.LarguraFaixa <= 0.18f,
            "largura estreita e dentro do vão das rodas: " +
            controlador.LarguraFaixa.ToString("F3") + " m");
        Check(faixa.position.y < 0.02f, "faixa rente ao piso: y=" + faixa.position.y.ToString("F3"));

        // ----- traçado: começa na partida, contorna o cone e fica no corredor -----
        Check(controlador.ContagemPontos > 300 && controlador.ComprimentoCaminho > 10f,
            "traçado contínuo com " + controlador.ContagemPontos + " amostras / " +
            controlador.ComprimentoCaminho.ToString("F2") + " m");
        Vector3 inicio = controlador.PontoMundo(0);
        Check(Mathf.Abs(inicio.x) < 0.05f && Mathf.Abs(inicio.z - FaixaGuiaSetup.ZInicio) < 0.08f,
            "início na linha de partida: " + inicio.ToString("F3"));

        float maiorX = 0f;
        float maiorZ = 0f;
        float menorDistancia = float.MaxValue;
        for (int i = 0; i < controlador.ContagemPontos; i++)
        {
            var p = controlador.PontoMundo(i);
            maiorX = Mathf.Max(maiorX, Mathf.Abs(p.x));
            maiorZ = Mathf.Max(maiorZ, p.z);
            menorDistancia = Mathf.Min(menorDistancia, Vector2.Distance(
                new Vector2(p.x, p.z), new Vector2(cone.position.x, cone.position.z)));
        }
        Check(maiorX < 2.20f, "faixa não encosta nas paredes: maior|x|=" + maiorX.ToString("F2") + " m");
        Check(maiorZ > cone.position.z + 1.40f,
            "laço passa atrás do cone: maior z=" + maiorZ.ToString("F2") + " m");

        float raioCone = RaioHorizontal(cone.gameObject);
        float folgaCentro = menorDistancia - raioCone;
        float folgaBorda = folgaCentro - controlador.LarguraFaixa * 0.5f;
        Check(menorDistancia > 1.30f,
            "faixa não fica colada no cone: menor distância=" + menorDistancia.ToString("F2") + " m");
        Check(folgaCentro > 1.05f && folgaBorda > 0.95f,
            "folga real para dar a volta: centro=" + folgaCentro.ToString("F2") +
            " m / borda=" + folgaBorda.ToString("F2") + " m (raio cone=" + raioCone.ToString("F2") + ")");

        // O laço precisa cobrir a volta ao redor do cone (quase 360 graus).
        var angulos = new List<float>();
        for (int i = 0; i < controlador.ContagemPontos; i++)
        {
            var p = controlador.PontoMundo(i);
            float d = Vector2.Distance(new Vector2(p.x, p.z),
                new Vector2(cone.position.x, cone.position.z));
            if (d > 2.60f) continue;
            float ang = Mathf.Atan2(p.z - cone.position.z, p.x - cone.position.x) * Mathf.Rad2Deg;
            angulos.Add((ang + 360f) % 360f);
        }
        angulos.Sort();
        float maiorVao = 0f;
        for (int i = 0; i < angulos.Count; i++)
        {
            float a = angulos[i];
            float b = i + 1 < angulos.Count ? angulos[i + 1] : angulos[0] + 360f;
            maiorVao = Mathf.Max(maiorVao, b - a);
        }
        float cobertura = angulos.Count > 0 ? 360f - maiorVao : 0f;
        Check(cobertura >= 300f, "laço contorna o cone: cobertura angular=" + cobertura.ToString("F0") + " graus");

        // ----- métrica: faixa centrada = 100; fora do centro baixa a nota -----
        var temp = new GameObject("TempAvaliadorFaixa");
        var av = temp.AddComponent<AvaliadorControleFaixa>();
        av.faixa = controlador;
        av.IniciarAmostragem();
        av.RegistrarAmostra(-0.275f, 0.275f, 0.50f); // centro exato entre rodas
        av.RegistrarAmostra(-0.275f, 0.275f, 0.50f);
        av.ConcluirAmostragem();
        Check(av.pontuacao > 99.9f && av.desvioMedio < 0.001f && av.equilibrioMedio < 0.001f,
            "faixa centrada entre as rodas = 100% (desvio/equilíbrio zerados)");

        av.IniciarAmostragem();
        av.RegistrarAmostra(-0.325f, 0.225f, 0.50f); // 5 cm fora do centro
        av.RegistrarAmostra(-0.325f, 0.225f, 0.50f);
        av.ConcluirAmostragem();
        Check(Mathf.Abs(av.desvioMedio - 0.05f) < 0.002f &&
              Mathf.Abs(av.equilibrioMedio - 0.10f) < 0.002f,
            "desvio e equilíbrio medidos corretamente: " + av.ResumoDetalhado());
        Check(av.pontuacao < 99f, "traçado descentralizado reduz a pontuação: " +
            av.pontuacao.ToString("F0") + "%");
        UnityEngine.Object.DestroyImmediate(temp);

        // ----- integração com o cronômetro -----
        Check(cron.avaliadorControle == avaliador, "cronômetro ligado ao avaliador");
        Check(avaliador.faixa == controlador && avaliador.cadeira == rig.transform,
            "avaliador ligado à faixa e ao XR Origin");
        Check(avaliador.rodaEsquerda != null && avaliador.rodaDireita != null,
            "rodas traseiras de referência ligadas");

        linhas.Add(falhas == 0 ? "[VERIFICACAO] 100% OK: nenhuma falha" :
                   "[VERIFICACAO] " + falhas + " falha(s)");
        File.WriteAllLines(Dir + "verificacao_faixa_controle.log", linhas);
    }

    static float RaioHorizontal(GameObject objeto)
    {
        var renderers = objeto.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return 0.25f;
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return Mathf.Max(b.extents.x, b.extents.z);
    }
}
#endif
