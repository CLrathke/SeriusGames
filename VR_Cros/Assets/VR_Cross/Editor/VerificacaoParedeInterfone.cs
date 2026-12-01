#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Validacoes numericas da janela da direita, folha branca e interfone.</summary>
public static class VerificacaoParedeInterfone
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    const string Dir = "/Users/christianlang/VR_Cros/Logs/";

    [MenuItem("VR_Cross/Verificacao parede direita + interfone")]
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
        var portaD = tudo.FirstOrDefault(t => t.name == "Porta_02");
        var portaE = tudo.FirstOrDefault(t => t.name == "Porta_01");
        var pilarD = tudo.FirstOrDefault(t => t.name == "Pilar_Direito");
        Check(portaD != null && portaE != null && pilarD != null,
            "Porta_02, Porta_01 e Pilar_Direito presentes");
        if (portaD == null || portaE == null || pilarD == null)
        {
            File.WriteAllLines(Dir + "verificacao_parede_interfone.log", linhas);
            return;
        }

        // ----- janela da parede direita -----
        var padraoJanela = new Regex(@"^Janela_\d+$");
        var janelasDir = tudo.Where(t => padraoJanela.IsMatch(t.name) && t.position.x > 2.5f).ToList();
        Check(janelasDir.Count == 1,
            "parede direita tem exatamente 1 janela (encontradas=" + janelasDir.Count + ")");
        if (janelasDir.Count == 1)
        {
            var j = janelasDir[0];
            Check(j.name == "Janela_02" && Mathf.Abs(j.position.z - 6.30f) < 0.05f,
                "janela restante e Janela_02 em z=" + j.position.z.ToString("F2") +
                " (ao lado direito da porta)");
            float dp = Vector3.Distance(j.position, pilarD.position);
            float dPorta = Vector3.Distance(j.position, portaD.position);
            Check(dp < dPorta,
                "janela fica mais perto do pilar (" + dp.ToString("F2") + " m) que da porta (" +
                dPorta.ToString("F2") + " m)");
        }
        Check(!tudo.Any(t => t.name == "Janela_04" || t.name.StartsWith("Janela_04_")),
            "Janela_04 (antes da porta direita) removida com molduras e peitoril");
        int vaosDir = tudo.Count(t => t.name.StartsWith("Parede_Direita_Vao_"));
        Check(vaosDir == 3,
            "vao da parede direita refeito para 1 janela (" + vaosDir + " segmentos)");

        // ----- folha branca na porta direita -----
        var folha = tudo.FirstOrDefault(t => t.name == "Folha_Branca_Porta_02");
        Check(folha != null, "Folha_Branca_Porta_02 recriada");
        if (folha != null)
        {
            Check(folha.parent == portaD, "folha branca e filha da Porta_02 (nao solta no vao)");
            var fr = folha.GetComponent<MeshRenderer>();
            Check(fr != null && fr.sharedMaterial != null && fr.sharedMaterial.name == "Placa_Branca",
                "folha branca com material " + (fr != null && fr.sharedMaterial != null
                    ? fr.sharedMaterial.name : "ausente"));
            Check(folha.position.x < portaD.position.x &&
                  Mathf.Abs(folha.position.z - portaD.position.z) < 0.2f,
                "folha na face interna da porta (x=" + folha.position.x.ToString("F3") +
                " < " + portaD.position.x.ToString("F3") + ", z=" + folha.position.z.ToString("F3") + ")");
            Check(folha.GetComponent<Collider>() == null, "folha branca sem colisor");
        }

        // ----- interfone cinza na entrada da Porta_01 -----
        var interfone = tudo.FirstOrDefault(t => t.name == "Interfone_Porta_01");
        Check(interfone != null, "Interfone_Porta_01 criado");
        if (interfone != null)
        {
            var corpo = interfone.Find("Corpo");
            var mr = corpo != null ? corpo.GetComponent<MeshRenderer>() : null;
            Check(mr != null && mr.sharedMaterial != null && mr.sharedMaterial.name == "Interfone_Cinza",
                "corpo do interfone cinza (" + (mr != null && mr.sharedMaterial != null
                    ? mr.sharedMaterial.name : "ausente") + ")");
            Check(interfone.position.x > portaE.position.x &&
                  interfone.position.z < portaE.position.z &&
                  Vector3.Distance(interfone.position, portaE.position) < 1f,
                "interfone na entrada da primeira porta esquerda: " +
                interfone.position.ToString("F3") + " (porta " + portaE.position.ToString("F3") + ")");
            Check(interfone.GetComponentsInChildren<Collider>(true).Length == 0,
                "interfone sem colisor");
            Check(interfone.GetComponentsInChildren<MonoBehaviour>(true).Length == 0,
                "interfone sem scripts/controles/UI");
        }

        linhas.Add(falhas == 0 ? "[VERIFICACAO] 100% OK: nenhuma falha" :
                   "[VERIFICACAO] " + falhas + " falha(s)");
        File.WriteAllLines(Dir + "verificacao_parede_interfone.log", linhas);
    }
}
#endif
