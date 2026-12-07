using System;
using SeriusGames.Entrada;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu de escolha do método de controle (IMU, voz, joystick, teclado/XR).
/// Usa botões de seleção em vez de Dropdown, para funcionar sem template TMP.
/// A escolha é aplicada ao RoteadorEntrada e lembrada entre sessões.
/// </summary>
public class MenuControle : MonoBehaviour
{
    public enum Metodo { TecladoXR, IMU, Voz, Joystick }

    static readonly string[] Nomes =
    {
        "Teclado / XR",
        "IMU (UDP)",
        "Voz",
        "Joystick USB"
    };

    [Header("UI")]
    public Button[] botoesMetodo;
    public Button botaoConfirmar;
    public TMP_Text textoStatus;

    [Header("Entrada modular")]
    public RoteadorEntrada roteador;
    public AdaptadorImuUdp adaptadorImu;
    // Adaptadores de voz/joystick podem ser adicionados aqui no futuro.

    const string ChaveMetodo = "VR_Cros_MetodoControle";
    int selecionado;

    void Awake()
    {
        selecionado = Mathf.Clamp(PlayerPrefs.GetInt(ChaveMetodo, 0), 0, Nomes.Length - 1);

        if (botoesMetodo != null)
        {
            for (int i = 0; i < botoesMetodo.Length; i++)
            {
                int indice = i;
                if (botoesMetodo[i] != null)
                    botoesMetodo[i].onClick.AddListener(() => Selecionar(indice));
            }
        }

        if (botaoConfirmar != null) botaoConfirmar.onClick.AddListener(Confirmar);

        AtualizarSelecao();
        AtualizarStatus("Método salvo: " + Nomes[selecionado] + " — clique em CONFIRMAR para aplicar.");
    }

    void Start()
    {
        AplicarMetodo(selecionado);
    }

    void Selecionar(int indice)
    {
        selecionado = Mathf.Clamp(indice, 0, Nomes.Length - 1);
        PlayerPrefs.SetInt(ChaveMetodo, selecionado);
        PlayerPrefs.Save();
        AtualizarSelecao();
        AtualizarStatus("Selecionado: " + Nomes[selecionado] + " — clique em CONFIRMAR.");
    }

    void Confirmar()
    {
        PlayerPrefs.SetInt(ChaveMetodo, selecionado);
        PlayerPrefs.Save();
        AplicarMetodo(selecionado);
    }

    void AplicarMetodo(int indice)
    {
        if (adaptadorImu != null) adaptadorImu.ativo = false;

        if (roteador == null)
        {
            AtualizarStatus("RoteadorEntrada não encontrado na cena.");
            return;
        }

        switch ((Metodo)indice)
        {
            case Metodo.TecladoXR:
                roteador.ativo = false;
                AtualizarStatus("Método ativo: Teclado / XR (padrão).");
                break;

            case Metodo.IMU:
                if (adaptadorImu != null)
                {
                    adaptadorImu.ativo = true;
                    roteador.ativo = true;
                    AtualizarStatus("Método ativo: IMU (UDP).");
                }
                else
                {
                    roteador.ativo = false;
                    AtualizarStatus("Adaptador IMU não encontrado na cena.");
                }
                break;

            case Metodo.Voz:
                roteador.ativo = true;
                AtualizarStatus("Método ativo: Voz (aguardando adaptador de voz).");
                break;

            case Metodo.Joystick:
                roteador.ativo = true;
                AtualizarStatus("Método ativo: Joystick USB (aguardando adaptador).");
                break;
        }
    }

    void AtualizarSelecao()
    {
        if (botoesMetodo == null) return;
        for (int i = 0; i < botoesMetodo.Length; i++)
        {
            var btn = botoesMetodo[i];
            if (btn == null) continue;
            var img = btn.targetGraphic as Image;
            if (img == null) continue;
            img.color = i == selecionado
                ? new Color(0.08f, 0.72f, 0.95f, 1f)
                : new Color(0.08f, 0.14f, 0.30f, 0.95f);
        }
    }

    void AtualizarStatus(string msg)
    {
        if (textoStatus != null) textoStatus.text = msg;
    }
}
