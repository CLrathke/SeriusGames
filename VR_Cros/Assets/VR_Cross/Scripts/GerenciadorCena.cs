using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRCross
{
    /// <summary>Gerenciador geral da cena do corredor.</summary>
    public class GerenciadorCena : MonoBehaviour
    {
        public static GerenciadorCena Instance { get; private set; }

        [Header("Referencias")]
        public GameObject cadeiraPrefab;
        public Transform pontoInicialJogador;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void Start()
        {
            if (cadeiraPrefab != null)
                Instantiate(cadeiraPrefab, Vector3.zero, Quaternion.identity);
        }

        public void ReiniciarCena()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void SairAplicacao()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
