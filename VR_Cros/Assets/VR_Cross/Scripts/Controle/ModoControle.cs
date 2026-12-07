namespace VRCross.Controle
{
    /// <summary>
    /// Modos de controle da cadeira.
    ///
    /// Apenas os modos que realmente funcionam com a ponte/hardware ficam
    /// expostos no menu. O modo Joystick usa o controle nativo do
    /// DirectLocomotion (comportamento anterior, com giro pelo olhar), por
    /// isso e o modo inicial seguro.
    /// </summary>
    public enum ModoControle
    {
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
