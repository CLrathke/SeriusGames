#if UNITY_EDITOR
using SeriusGames.Entrada;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRCross;
using VRCross.Controle;

/// <summary>
/// Monta em um clique a integracao de modos de controle da cadeira:
/// perfil de entrada, roteador, adaptadores (EMOTIV, voz, IMU e joystick),
/// gerenciador de modo e menu.
///
/// Uso: menu VR_Cross > Controle > Configurar Controle Completo.
/// Pode rodar mais de uma vez: reaproveita o objeto e os adaptadores existentes.
/// </summary>
public static class ConfigurarControleCompleto
{
    const string PastaSettings = "Assets/Settings";
    const string CaminhoPerfil = "Assets/Settings/PerfilEntrada_ControleCompleto.asset";
    const string NomeObjeto = "ControleModos_Cadeira";

    [MenuItem("VR_Cross/Controle/Configurar Controle Completo")]
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(PastaSettings))
            AssetDatabase.CreateFolder("Assets", "Settings");

        PerfilEntrada perfil = CriarPerfil();

        GameObject raiz = GameObject.Find(NomeObjeto);
        if (raiz == null)
        {
            raiz = new GameObject(NomeObjeto);
            Undo.RegisterCreatedObjectUndo(raiz, "Criar Controle de Modos");
        }

        // --- Roteador + adaptadores -------------------------------------------------
        var roteador = Obter<RoteadorEntrada>(raiz);
        roteador.perfil = perfil;
        roteador.ativo = false; // o gerenciador liga conforme o modo

        AdaptadorImuUdp emotiv = ObterImu(raiz, "EMOTIV", 5005);
        var voz = Obter<AdaptadorVozUdp>(raiz);
        voz.id = "Voz";
        voz.port = 5006;
        voz.ativo = false;

        AdaptadorImuUdp imu = ObterImu(raiz, "IMU", 5007);

        var joystick = Obter<AdaptadorJoystick>(raiz);
        joystick.id = "Joystick";
        joystick.ativo = false;

        roteador.dispositivos.Clear();
        roteador.dispositivos.Add(emotiv);
        roteador.dispositivos.Add(voz);
        roteador.dispositivos.Add(imu);
        roteador.dispositivos.Add(joystick);

        // --- Gerenciador + menu -----------------------------------------------------
        var gerenciador = Obter<GerenciadorModoControle>(raiz);
        gerenciador.entradaModular = roteador;
        gerenciador.adaptadorEmotiv = emotiv;
        gerenciador.adaptadorVoz = voz;
        gerenciador.adaptadorImu = imu;
        gerenciador.adaptadorJoystick = joystick;
        gerenciador.modoInicial = ModoControle.Joystick;
        gerenciador.usarJoystickNativo = true;
        // Nao guarda o ultimo modo entre sessoes: se o usuario testar Voz/EMOTIV
        // sem a ponte ligada, a cadeira nao fica parada no Play seguinte.
        gerenciador.salvarPreferencia = false;

        var menu = Obter<MenuModoControle>(raiz);
        menu.gerenciador = gerenciador;
        menu.mostrarAoIniciar = true;

        // --- Cena: DirectLocomotion e Cadeira --------------------------------------
        var locomotion = Object.FindAnyObjectByType<DirectLocomotion>(FindObjectsInactive.Include);
        var cadeira = Object.FindAnyObjectByType<CadeiraC400Controller>(FindObjectsInactive.Include);

        gerenciador.locomotion = locomotion;
        gerenciador.cadeira = cadeira;

        var real = Obter<CadeiraRealControl>(raiz);
        real.adaptador = emotiv;
        real.roteador = roteador;
        real.locomotion = locomotion;
        real.cadeira = cadeira;
        real.gerenciador = gerenciador;
        EditorUtility.SetDirty(real);

        if (locomotion != null)
        {
            locomotion.entradaModular = roteador;
            locomotion.aceitarControlesNativos = true;
            locomotion.aceitarGiroModular = false;
            locomotion.moverNaDirecaoDoRig = false;
            EditorUtility.SetDirty(locomotion);
        }
        else
        {
            Debug.LogWarning("[CONTROLE] DirectLocomotion nao encontrado na cena. " +
                             "Arraste o rig manualmente para o GerenciadorModoControle.");
        }

        if (cadeira != null)
        {
            if (cadeira.locomotion == null) cadeira.locomotion = locomotion;
            cadeira.girarComOlhar = true; // modo padrao preservado
            EditorUtility.SetDirty(cadeira);
        }
        else
        {
            Debug.LogWarning("[CONTROLE] CadeiraC400Controller nao encontrada na cena.");
        }

        EditorUtility.SetDirty(roteador);
        EditorUtility.SetDirty(gerenciador);
        EditorUtility.SetDirty(menu);
        EditorUtility.SetDirty(perfil);

        EditorSceneManager.MarkSceneDirty(raiz.scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = raiz;

        Debug.Log("[CONTROLE] Integracao configurada. Modo padrao: Joystick (nativo). " +
                  "Menu: Tab no PC ou botao Start/menu do controle. Portas UDP: " +
                  "EMOTIV 5005 (imagética) | Voz 5006 | EMOTIV só IMU 5007.");
    }

    private static PerfilEntrada CriarPerfil()
    {
        var perfil = AssetDatabase.LoadAssetAtPath<PerfilEntrada>(CaminhoPerfil);
        if (perfil == null)
        {
            perfil = ScriptableObject.CreateInstance<PerfilEntrada>();
            AssetDatabase.CreateAsset(perfil, CaminhoPerfil);
        }

        perfil.mapeamentos.Clear();

        // EMOTIV: imagética move para frente; yaw calibrado da cabeça gira.
        // pitch também é mapeado para o modo IMU-only (--somente-mot), em que
        // a ponte envia comandos digitais estáveis (-1/0/+1).
        Add(perfil, "EMOTIV", "forward", AcaoEntrada.MovimentoY, 1.3f, 0.08f, false);
        Add(perfil, "EMOTIV", "pitch", AcaoEntrada.MovimentoY, 1.0f, 0.15f, false);
        Add(perfil, "EMOTIV", "yaw", AcaoEntrada.Giro, 1.2f, 0.25f, false);

        // Voz: comandos pontuais da ponte_voz.py.
        Add(perfil, "Voz", "forward", AcaoEntrada.MovimentoY, 1f, 0.10f, false);
        Add(perfil, "Voz", "backward", AcaoEntrada.MovimentoY, 1f, 0.10f, true);
        Add(perfil, "Voz", "turn", AcaoEntrada.Giro, 1f, 0.05f, false);
        Add(perfil, "Voz", "iniciar", AcaoEntrada.Iniciar, 1f, 0.50f, false);
        Add(perfil, "Voz", "parar", AcaoEntrada.Parar, 1f, 0.50f, false);

        // IMU genérico (porta 5007): mesmo contrato do EMOTIV.
        Add(perfil, "IMU", "pitch", AcaoEntrada.MovimentoY, 1.3f, 0.10f, false);
        Add(perfil, "IMU", "yaw", AcaoEntrada.Giro, 1.2f, 0.25f, false);

        // Joystick modular opcional.
        Add(perfil, "Joystick", "axisY", AcaoEntrada.MovimentoY, 1f, 0.12f, false);
        Add(perfil, "Joystick", "axisX", AcaoEntrada.Giro, 1f, 0.12f, false);
        Add(perfil, "Joystick", "iniciar", AcaoEntrada.Iniciar, 1f, 0.50f, false);
        Add(perfil, "Joystick", "parar", AcaoEntrada.Parar, 1f, 0.50f, false);

        EditorUtility.SetDirty(perfil);
        return perfil;
    }

    private static void Add(PerfilEntrada perfil, string origem, string sinal,
        AcaoEntrada acao, float escala, float zonaMorta, bool inverter)
    {
        perfil.mapeamentos.Add(new PerfilEntrada.Mapeamento
        {
            origem = origem,
            sinal = sinal,
            acao = acao,
            escala = escala,
            zonaMorta = zonaMorta,
            inverter = inverter
        });
    }

    private static T Obter<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        if (c == null) c = Undo.AddComponent<T>(go);
        return c;
    }

    private static AdaptadorImuUdp ObterImu(GameObject go, string id, int porta)
    {
        foreach (var a in go.GetComponents<AdaptadorImuUdp>())
        {
            if (a != null && a.id == id)
            {
                a.port = porta;
                a.ativo = false;
                return a;
            }
        }

        var novo = Undo.AddComponent<AdaptadorImuUdp>(go);
        novo.id = id;
        novo.port = porta;
        novo.ativo = false;
        novo.timeout = 0.6f;
        return novo;
    }
}
#endif
