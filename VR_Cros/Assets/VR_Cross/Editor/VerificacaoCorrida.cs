#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Validacoes numericas e simulacao da corrida com 2 passagens pela faixa (sem menu).</summary>
public static class VerificacaoCorrida
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Chave = "VR_Cros_Corrida_Tempos";
    const string Dir = "/Users/christianlang/VR_Cros/Logs/";
    const float ZFaixaEsperado = 1f;

    [MenuItem("VR_Cross/Verificacao da corrida")]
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
        var cone = tudo.FirstOrDefault(t => t.name == "Traffic_Cone");
        var rig = tudo.FirstOrDefault(t => t.name == "XR Origin (VR)");
        var faixa = tudo.FirstOrDefault(t => t.name == "Faixa_Partida_Branca");
        var cron = tudo.Select(t => t.GetComponent<CorridaCronometro>())
                       .FirstOrDefault(c => c != null);
        var movimento = tudo.Select(t => t.GetComponent<DirectLocomotion>())
                            .FirstOrDefault(m => m != null);

        Check(cone != null && rig != null, "cone e XR Origin presentes");
        Check(faixa != null, "faixa branca de partida criada");
        Check(cron != null, "CorridaCronometro presente");
        if (cone == null || rig == null || cron == null || faixa == null)
        {
            linhas.Add("[VERIFICACAO] " + falhas + " falha(s) - simulacao abortada");
            File.WriteAllLines(Dir + "verificacao_corrida.log", linhas);
            return;
        }

        // ----- cone: centralizado e a 6 m -----
        Check(Mathf.Abs(cone.position.x) < 0.02f,
            "cone centralizado: x=" + cone.position.x.ToString("F3"));
        float dist = Vector3.Distance(
            new Vector3(rig.position.x, 0f, rig.position.z),
            new Vector3(cone.position.x, 0f, cone.position.z));
        Check(Mathf.Abs(dist - 6f) < 0.02f, "distancia cadeira-cone = " + dist.ToString("F3") + " m");

        var mr = cone.GetComponent<MeshRenderer>();
        var mat = mr != null ? mr.sharedMaterial : null;
        Check(mat != null && mat.name == "Cone_Laranja_URP" &&
              mat.shader != null && mat.shader.name.Contains("Universal Render Pipeline"),
            "cone com material URP Lit: " + (mat != null ? mat.name : "ausente"));
        Check(mat != null && mat.GetTexture("_BaseMap") != null &&
              mat.GetTexture("_BumpMap") != null && mat.GetTexture("_MetallicGlossMap") != null,
            "texturas do cone (albedo/normal/metallic) aplicadas");
        if (mat != null && mat.GetTexture("_BaseMap") != null)
            Check(mat.GetColor("_BaseColor").r > 0.99f,
                "cor do cone preserva a textura laranja (BaseColor=" + mat.GetColor("_BaseColor") + ")");
        Check(mat != null && mat.GetTexture("_EmissionMap") != null &&
              mat.GetColor("_EmissionColor").r > 0.50f,
            "realce suave do cone para leitura a 6 m (sem perder a textura)");

        // ----- faixa 1 m a frente -----
        Check(Mathf.Abs(faixa.position.z - ZFaixaEsperado) < 0.02f && faixa.position.y < 0.02f,
            "faixa 1 m a frente da cadeira: z=" + faixa.position.z.ToString("F3"));
        Check(Mathf.Abs(faixa.localScale.x - 5.6f) < 0.05f && faixa.localScale.y < 0.02f &&
              faixa.localScale.z >= 0.20f,
            "faixa atravessa o corredor, e fina e visivel (" + faixa.localScale + ")");
        Check(faixa.GetComponent<Collider>() == null, "faixa sem colisor");
        var fm = faixa.GetComponent<MeshRenderer>()?.sharedMaterial;
        Check(fm != null && fm.name == "Faixa_Partida_Branca" &&
              fm.GetColor("_BaseColor").r > 0.9f,
            "faixa branca (" + (fm != null ? fm.name : "ausente") + ")");

        // ----- sem menu / UI / audio -----
        Check(!tudo.Any(t => t.name == "Game_Menu"), "nenhum Game_Menu na cena");
        var tipo = typeof(CorridaCronometro);
        const BindingFlags Todos = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Check(tipo.GetField("menu", Todos) == null && tipo.GetField("botaoIniciar", Todos) == null &&
              tipo.GetMethod("IniciarGame", Todos) == null,
            "cronometro nao tem mais menu/botao");
        var campoEstado = tipo.GetField("estado", BindingFlags.Instance | BindingFlags.NonPublic);
        Check(campoEstado != null &&
              !Enum.GetNames(campoEstado.FieldType).Contains("Menu") &&
              campoEstado.GetValue(cron).ToString() == "AguardandoFaixa",
            "jogo comeca ativo, aguardando a faixa (sem estado Menu)");

        var resultado = cron.resultado;
        Check(resultado != null && !resultado.activeSelf,
            "resultado escondido ate a tentativa terminar (sem tempo na tela durante a corrida)");
        var texto = resultado != null ? resultado.GetComponentInChildren<TextMeshProUGUI>(true) : null;
        Check(texto != null && cron.textoResultado == texto, "texto do resultado ligado");
        var src = cron.GetComponent<AudioSource>();
        Check(src != null && src.clip != null && src.clip.name == "inicio_contagem" &&
              !src.loop && !src.playOnAwake,
            "som leve de inicio configurado (sem loop, nao toca sozinho)");

        Check(cron.cadeira == rig && cron.cone == cone &&
              Mathf.Abs(cron.zFaixa - ZFaixaEsperado) < 0.02f,
            "referencias do cronometro conferidas");
        var campoPassagensParaIniciar = tipo.GetField("passagensParaIniciar", Todos);
        var campoPassagensAtuais = tipo.GetField("passagensAtuais", Todos);
        Check(campoPassagensParaIniciar != null && cron.passagensParaIniciar == 2,
            "cronometro configurado para iniciar na 2ª passagem para frente");
        Check(campoPassagensAtuais != null, "contador de passagens presente");
        Check(movimento != null && movimento.rig == rig,
            "DirectLocomotion move o XR Origin (sem controles novos)");

        // ----- simulacao (com backup dos tempos do usuario) -----
        string backup = PlayerPrefs.HasKey(Chave) ? PlayerPrefs.GetString(Chave) : null;
        string arquivo = Path.Combine(Application.persistentDataPath, "VR_Cros", "tempos_corrida.json");
        string backupArquivo = File.Exists(arquivo) ? File.ReadAllText(arquivo) : null;
        int antes = CorridaCronometro.ContarRegistros();
        var posOriginal = rig.position;
        try
        {
            var update = tipo.GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            var campoEsconder = tipo.GetField("esconderResultadoEm", Todos);
            Check(update != null && campoEsconder != null,
                "Update e prazo do resultado acessiveis para simulacao");

            void Mover(float z)
            {
                rig.position = new Vector3(0f, posOriginal.y, z);
                update.Invoke(cron, null);
            }
            int Passagens() => campoPassagensAtuais != null ? (int)campoPassagensAtuais.GetValue(cron) : -1;

            // Antes da faixa: nada acontece, nenhum resultado aparece.
            Mover(ZFaixaEsperado - 0.5f);
            Check(resultado == null || !resultado.activeSelf,
                "antes da faixa nao ha tempo na tela");
            Check(campoEstado.GetValue(cron).ToString() == "AguardandoFaixa" && Passagens() == 0,
                "antes da faixa o jogo esta aguardando");

            // 1ª passagem para frente: silenciosa, nao inicia nem salva nada.
            Mover(ZFaixaEsperado + 0.5f);
            Check(campoEstado.GetValue(cron).ToString() == "AguardandoFaixa" && Passagens() == 1,
                "1ª passagem para frente nao inicia a contagem");
            Check(resultado == null || !resultado.activeSelf,
                "1ª passagem nao mostra tempo na tela");
            Check(CorridaCronometro.ContarRegistros() == antes,
                "1ª passagem nao grava registro");

            // Voltar para trás da faixa nao conta como passagem de largada.
            Mover(ZFaixaEsperado - 0.5f);
            Check(campoEstado.GetValue(cron).ToString() == "AguardandoFaixa" && Passagens() == 1,
                "voltar para trás da faixa nao zera nem soma passagem");

            // 2ª passagem para frente: contagem comeca, ainda sem tempo na tela.
            Mover(ZFaixaEsperado + 0.5f);
            Check(campoEstado.GetValue(cron).ToString() == "Correndo",
                "2ª passagem para frente dispara a contagem sem menu/botao");
            Check(resultado == null || !resultado.activeSelf,
                "durante a corrida ainda NAO ha tempo na tela");
            Check(CorridaCronometro.ContarRegistros() == antes,
                "inicio da contagem nao salva tempo antes do cone");

            // Chega ao cone: tempo aparece e e salvo.
            Mover(6f);
            Check(campoEstado.GetValue(cron).ToString() == "Concluido",
                "chegar ao cone encerra a tentativa");
            Check(resultado != null && resultado.activeSelf,
                "tempo aparece na tela SOMENTE depois de concluir");
            Check(texto != null && texto.text.StartsWith("Tempo:"),
                "texto do resultado preenchido: " + (texto != null ? texto.text : "-"));
            Check(CorridaCronometro.ContarRegistros() == antes + 1,
                "tempo salvo (registros " + antes + " -> " + CorridaCronometro.ContarRegistros() + ")");
            Check(File.Exists(arquivo), "JSON de tempos gravado em " + arquivo);

            // O resultado permanece visivel ao voltar ao ponto de partida,
            // para o usuario ver o tempo; so some na 2a passagem (inicio real).
            Mover(ZFaixaEsperado - 0.5f);
            Check(resultado != null && resultado.activeSelf,
                "voltando ao ponto de partida o tempo continua visivel");
            Mover(ZFaixaEsperado + 0.5f);
            Check(Passagens() == 1 && (resultado != null && resultado.activeSelf),
                "1ª passagem da nova tentativa nao inicia nem esconde o resultado");
            Mover(ZFaixaEsperado - 0.5f);
            Mover(ZFaixaEsperado + 0.5f);
            Check(campoEstado.GetValue(cron).ToString() == "Correndo",
                "2ª passagem da nova tentativa inicia a contagem");
            Check(resultado == null || !resultado.activeSelf,
                "resultado some apenas quando a nova contagem comeca");
            Check(CorridaCronometro.ContarRegistros() == antes + 1,
                "nova tentativa nao duplica registro");

            // ----- empurrar contra o cone: bloqueia na horizontal, nao sobe -----
            if (movimento != null)
            {
                var tipoMov = typeof(DirectLocomotion);
                var onEnable = tipoMov.GetMethod("OnEnable", Todos);
                var onDisable = tipoMov.GetMethod("OnDisable", Todos);
                var headOriginal = movimento.head;
                bool headEraNulo = movimento.head == null;
                if (headEraNulo) movimento.head = Camera.main != null ? Camera.main.transform : null;
                onEnable?.Invoke(movimento, null);
                try
                {
                    rig.position = new Vector3(0f, posOriginal.y, 6f - 0.75f);
                    float yBase = rig.position.y;
                    for (int i = 0; i < 40; i++)
                        movimento.MoveWithInput(new Vector2(0f, 1f), 0.02f);
                    Check(Mathf.Abs(rig.position.y - yBase) <= 0.01f,
                        "cadeira NAO sobe ao encostar no cone: y=" + rig.position.y.ToString("F3"));
                    Check(rig.position.z > 6f - 1.20f && rig.position.z < 6f - 0.20f,
                        "cone bloqueia na horizontal sem deixar passar: z=" + rig.position.z.ToString("F3"));
                }
                finally
                {
                    onDisable?.Invoke(movimento, null);
                    if (headEraNulo) movimento.head = headOriginal;
                }
            }
        }
        catch (Exception e)
        {
            Check(false, "simulacao: " + e.Message);
        }
        finally
        {
            rig.position = posOriginal;
            if (backup == null) PlayerPrefs.DeleteKey(Chave);
            else PlayerPrefs.SetString(Chave, backup);
            PlayerPrefs.Save();
            // O teste tambem escreve no arquivo JSON: restaura o estado anterior.
            if (backupArquivo == null)
            {
                if (File.Exists(arquivo)) File.Delete(arquivo);
            }
            else File.WriteAllText(arquivo, backupArquivo);
            if (resultado != null) resultado.SetActive(false);
        }

        linhas.Add(falhas == 0 ? "[VERIFICACAO] 100% OK: nenhuma falha" :
                   "[VERIFICACAO] " + falhas + " falha(s)");
        File.WriteAllLines(Dir + "verificacao_corrida.log", linhas);
    }
}
#endif
