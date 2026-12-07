namespace VRCross.Controle
{
    /// <summary>
    /// Modos de controle da cadeira. O modo padrao preserva exatamente o
    /// comportamento atual do VR Cros (joystick/teclado + giro pelo olhar).
    /// </summary>
    public enum ModoControle
    {
        /// <summary>Comportamento atual do VR Cros: olhar gira, joystick/teclado andam.</summary>
        PadraoVRCros = 0,

        /// <summary>Joystick/controle VR (nativo do DirectLocomotion).</summary>
        Joystick = 1,

        /// <summary>EMOTIV Insight via ponte UDP (imagética + IMU).</summary>
        Emotiv = 2,

        /// <summary>Comandos de voz via ponte UDP (frente/para/esquerda/direita).</summary>
        Voz = 3,

        /// <summary>IMU da cabeca via ponte UDP (mesmo contrato do EMOTIV).</summary>
        Imu = 4
    }
}
