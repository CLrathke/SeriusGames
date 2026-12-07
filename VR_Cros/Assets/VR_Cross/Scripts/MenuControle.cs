using System;
using System.Collections.Generic;
using SeriusGames.Entrada;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu de escolha do método de controle (IMU, voz, joystick, teclado/XR).
/// O jogador seleciona uma opção e o RoteadorEntrada é configurado em runtime.
/// </summary>
public class MenuControle : MonoBehaviour
{
    public enum Metodo { TecladoXR, IMU, Voz, Joystick }

    [Header("UI")]
    public TMP_Dropdown dropdownMetodo;
    public Button botaoConfirmar;
    public TMP_Text textoStatus;

    [Header("Entrada modular")]
    public RoteadorEntrada roteador;
    public AdaptadorImuUdp adaptadorImu;
    // Adicione aqui adaptadores de voz/joystick quando existirem.

    const string ChaveMetodo = "VR_Cros_MetodoControle";

    void Awake()
    {
        if (dropdownMetodo != null)
        {
            dropdownMetodo.ClearOptions();
            dropdownMetodo.AddOptions(new List<string> { "Teclado / XR", "IMU (UDP)", "Voz", "Joystick USB" });
            dropdownMetodo.value = PlayerPrefs.GetInt(ChaveMetodo, 0);
        }
        if (botaoConfirmar != null) botaoConfirmar.onClick.AddListener(Confirmar);
        AtualizarStatus();
    }

    void Confirmar()
    {
        PlayerPrefs.SetInt(ChaveMetodo, dropdownMetodo != null ? dropdownMetodo.value : 0);
        PlayerPrefs.Save();

        if (roteador == null)
        {
            AtualizarStatus("RoteadorEntrada não encontrado na cena.");
            return;
        }

        // Desliga todos os adaptadores antes de ligar o escolhido.
        if (adaptadorImu != null) adaptadorImu.ativo = false;

        switch ((Metodo)(dropdownMetodo != null ? dropdownMetodo.value : 0))
        {
            case Metodo.TecladoXR:
                roteador.ativo = false;
                AtualizarStatus("Controle: Teclado / XR (padrão).");
                break;
            case Metodo.IMU:
                if (adaptadorImu != null)
                {
                    adaptadorImu.ativo = true;
                    roteador.ativo = true;
                    AtualizarStatus("Controle: IMU (UDP) ativado.");
                }
                else AtualizarStatus("Adaptador IMU não encontrado.");
                break;
            case Metodo.Voz:
                roteador.ativo = true;
                AtualizarStatus("Controle: Voz (adaptador não implementado ainda).");
                break;
            case Metodo.Joystick:
                roteador.ativo = true;
                AtualizarStatus("Controle: Joystick USB (adaptador não implementado ainda).");
                break;
        }
    }

    void AtualizarStatus(string msg = null)
    {
        if (textoStatus == null) return;
        if (msg != null) { textoStatus.text = msg; return; }
        string[] nomes = { "Teclado / XR", "IMU (UDP)", "Voz", "Joystick USB" };
        int v = PlayerPrefs.GetInt(ChaveMetodo, 0);
        textoStatus.text = "Método salvo: " + nomes[Mathf.Clamp(v, 0, nomes.Length - 1)];
    }
}