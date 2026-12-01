namespace Nuggets10.PedestrianSystem
{
    #if UNITY_EDITOR
    using UnityEditor;
    #endif
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using UnityEngine;

    /// <summary>
    /// Controlador do Pedestrian Navigation System adaptado à Fase 2:
    /// spawn determinístico, nós de spawn marcados e semente por pedestre.
    /// </summary>
    public class PedestrianSystemController : MonoBehaviour
    {
        [Header("Pedestrian configuration values")]
        [Tooltip("The pedestrian prefab")]
        public GameObject pedestrianPrefab;

        [Tooltip("Variações de NPC usadas em ciclo. Se vazio, usa pedestrianPrefab.")]
        public GameObject[] pedestrianPrefabs;

        [Tooltip("The minimum speed of the pedestrians")]
        public float minimumSpeed = 0.5f;

        [Tooltip("The maximum speed of the pedestrians")]
        public float maximumSpeed = 2.0f;

        [Tooltip("The number of pedestrians to spawn")]
        public int pedestrianNumber = 5;

        [Tooltip("Semente determinística: mesma cena, mesmas caminhadas.")]
        public int seed = 77;

        [Tooltip("Deslocamento determinístico no spawn para evitar NPCs empilhados no mesmo nó.")]
        public float spawnJitter = 1.2f;

        [Tooltip("Do the pedestrians have a random wait time at each node?")]
        public bool hasWaitTime = false;

        [Tooltip("Minimum amount of time a pedestrian can wait at a node")]
        public float minimumWaitTime = 0f;

        [Tooltip("Maximum amount of time a pedestrian can wait at a node")]
        public float maximumWaitTime = 1f;

        [Tooltip("Do the pedestrians change their color each time they spawn?")]
        public bool useRandomColor = false;
        public List<Color> colors = new List<Color>();

        [Header("Nodes configuration")]
        [Tooltip("The parent object of all nodes")]
        public GameObject nodesParent;

        private GameObject mainNode;
        private readonly List<GameObject> nodes = new List<GameObject>();
        private readonly List<GameObject> spawnNodes = new List<GameObject>();

        private void Start()
        {
            if (minimumWaitTime > maximumWaitTime)
            {
                Debug.LogError("Minimum pedestrian wait time cannot be greater than maximum pedestrian wait time");
                return;
            }
            bool temVariacoes = pedestrianPrefabs != null && pedestrianPrefabs.Length > 0 &&
                                pedestrianPrefabs.All(p => p != null);
            if (!temVariacoes && pedestrianPrefab == null)
            {
                Debug.LogError("[Pedestres] Prefab de pedestre não atribuído em " + gameObject.name);
                return;
            }
            if (nodesParent == null)
            {
                Debug.LogError("[Pedestres] nodesParent não atribuído em " + gameObject.name);
                return;
            }

            foreach (Transform child in nodesParent.transform)
            {
                var node = child.GetComponent<PedestrianSystemNode>();
                if (node == null)
                {
                    Debug.LogError("Node " + child.name + " is missing a PedestrianSystemNode component");
                    continue;
                }

                nodes.Add(child.gameObject);
                if (node.permiteSpawn) spawnNodes.Add(child.gameObject);
                Debug.Log("Node " + child.name + " adicionado à malha de pedestres");
            }

            if (spawnNodes.Count == 0)
            {
                Debug.LogWarning("[Pedestres] Nenhum nó com permiteSpawn em " + gameObject.name);
                spawnNodes.AddRange(nodes);
            }
            if (spawnNodes.Count == 0) return;

            var rng = new System.Random(seed);
            var occupiedNodes = new HashSet<Transform>();
            int criados = 0;

            while (criados < pedestrianNumber)
            {
                GameObject spawnPoint;
                if (occupiedNodes.Count < spawnNodes.Count)
                {
                    do
                    {
                        spawnPoint = spawnNodes[rng.Next(spawnNodes.Count)];
                    }
                    while (occupiedNodes.Contains(spawnPoint.transform));
                    occupiedNodes.Add(spawnPoint.transform);
                }
                else
                {
                    spawnPoint = spawnNodes[rng.Next(spawnNodes.Count)];
                }

                // Com 150 NPCs alguns nós de spawn são reutilizados: jitter pequeno e
                // determinístico evita que dois pedestres apareçam exatamente sobrepostos.
                Vector3 posicaoSpawn = spawnPoint.transform.position;
                if (spawnJitter > 0f)
                {
                    posicaoSpawn.x += (float)(rng.NextDouble() * 2.0 - 1.0) * spawnJitter;
                    posicaoSpawn.z += (float)(rng.NextDouble() * 2.0 - 1.0) * spawnJitter * 0.35f;
                }

                GameObject modelo = temVariacoes
                    ? pedestrianPrefabs[criados % pedestrianPrefabs.Length]
                    : pedestrianPrefab;
                GameObject pedestre = Instantiate(modelo, posicaoSpawn,
                                                  Quaternion.identity, transform);
                pedestre.name = "Pedestre_" + (criados + 1).ToString("00");

                if (useRandomColor && colors.Count > 0)
                {
                    Color cor = colors[rng.Next(colors.Count)];
                    foreach (var r in pedestre.GetComponentsInChildren<Renderer>())
                        r.material.color = cor;
                }

                var mover = pedestre.GetComponent<PedestrianMover>();
                if (mover != null)
                {
                    float velocidade = (float)(minimumSpeed +
                        rng.NextDouble() * Mathf.Max(0f, maximumSpeed - minimumSpeed));
                    mover.Initialize(spawnPoint.GetComponent<PedestrianSystemNode>(),
                                     velocidade, hasWaitTime, minimumWaitTime, maximumWaitTime,
                                     seed * 397 + criados + 1);
                }

                criados++;
            }
        }

        public void AddNode()
        {
            #if UNITY_EDITOR
            string[] guids = AssetDatabase.FindAssets("t:Prefab PedestrianSystemNodePrefab");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                mainNode = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            #endif

            if (mainNode != null)
                Instantiate(mainNode, Vector3.zero, Quaternion.identity);
        }
    }
}
