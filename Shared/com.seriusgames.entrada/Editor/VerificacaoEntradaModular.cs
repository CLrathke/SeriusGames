#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SeriusGames.Entrada.Editor
{
    /// <summary>
    /// Testa o roteador sem hardware: injeta sinais falsos e confere o estado
    /// resultante. Roda no menu ou em batchmode (-executeMethod).
    /// </summary>
    public static class VerificacaoEntradaModular
    {
        [MenuItem("SeriusGames/Verificacao entrada modular")]
        public static void Run()
        {
            int falhas = 0;
            var linhas = new List<string>();

            void Check(bool ok, string msg)
            {
                string linha = (ok ? "[OK] " : "[FALHA] ") + msg;
                linhas.Add(linha);
                Debug.Log(linha);
                if (!ok) falhas++;
            }

            var go = new GameObject("Teste_RoteadorEntrada");
            try
            {
                var router = go.AddComponent<RoteadorEntrada>();
                var perfil = ScriptableObject.CreateInstance<PerfilEntrada>();
                perfil.mapeamentos.Add(new PerfilEntrada.Mapeamento
                {
                    origem = "IMU", sinal = "forward", acao = AcaoEntrada.MovimentoY,
                    escala = 1f, zonaMorta = 0.15f
                });
                perfil.mapeamentos.Add(new PerfilEntrada.Mapeamento
                {
                    origem = "IMU", sinal = "turn", acao = AcaoEntrada.Giro,
                    escala = 0.5f, inverter = true, zonaMorta = 0.05f
                });
                perfil.mapeamentos.Add(new PerfilEntrada.Mapeamento
                {
                    origem = "Voz", sinal = "iniciar", acao = AcaoEntrada.Iniciar,
                    escala = 1f, zonaMorta = 0.5f
                });
                router.perfil = perfil;
                router.ativo = true;

                router.Estado.Limpar();
                router.ProcessarSinal(new SinalEntrada("IMU", "forward", 1f));
                Check(Mathf.Abs(router.Estado.Movimento.y - 1f) < 0.001f,
                    "sinal forward vira MovimentoY = 1");

                router.Estado.Limpar();
                router.ProcessarSinal(new SinalEntrada("IMU", "forward", 0.05f));
                Check(router.Estado.Movimento.sqrMagnitude < 0.0001f,
                    "zona morta bloqueia sinal fraco");

                router.Estado.Limpar();
                router.ProcessarSinal(new SinalEntrada("IMU", "turn", 0.8f));
                Check(Mathf.Abs(router.Estado.Giro + 0.4f) < 0.001f,
                    "giro respeita escala 0.5 e inversao");

                router.ativo = false;
                router.Estado.Limpar();
                router.ProcessarSinal(new SinalEntrada("IMU", "forward", 1f));
                Check(router.Estado.Movimento.sqrMagnitude < 0.0001f,
                    "roteador desligado nao produz movimento");
                router.ativo = true;

                router.Estado.Limpar();
                router.ProcessarSinal(new SinalEntrada("IMU", "forward", 1f, false));
                Check(router.Estado.Movimento.sqrMagnitude < 0.0001f,
                    "sinal antigo (nao fresco) e descartado");

                router.Estado.Limpar();
                router.ProcessarSinal(new SinalEntrada("Outro", "forward", 1f));
                router.ProcessarSinal(new SinalEntrada("IMU", "desconhecido", 1f));
                Check(router.Estado.Movimento.sqrMagnitude < 0.0001f,
                    "origem/sinal fora do perfil sao ignorados");

                router.Estado.Limpar();
                router.ProcessarSinal(new SinalEntrada("Voz", "iniciar", 1f));
                Check(router.Estado.Iniciar, "comando de voz vira acao Iniciar");

                router.Estado.Limpar();
                router.ProcessarSinal(new SinalEntrada("IMU", "forward", 0.8f));
                router.ProcessarSinal(new SinalEntrada("IMU", "forward", 0.8f));
                Check(Mathf.Abs(router.Estado.Movimento.y - 1f) < 0.001f,
                    "sinais somados ficam limitados a 1");

                router.perfil = null;
                router.Estado.Limpar();
                router.ProcessarSinal(new SinalEntrada("IMU", "forward", 1f));
                Check(router.Estado.Movimento.sqrMagnitude < 0.0001f,
                    "sem perfil o estado permanece zerado");

                Object.DestroyImmediate(perfil);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }

            string resumo = falhas == 0
                ? "[VERIFICACAO] 100% OK: nenhuma falha"
                : "[VERIFICACAO] " + falhas + " falha(s)";
            linhas.Add(resumo);
            Debug.Log(resumo);

            try
            {
                string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs");
                Directory.CreateDirectory(dir);
                File.WriteAllLines(Path.Combine(dir, "verificacao_entrada_modular.log"), linhas);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ENTRADA] nao foi possivel gravar log: " + e.Message);
            }
        }
    }
}
#endif
