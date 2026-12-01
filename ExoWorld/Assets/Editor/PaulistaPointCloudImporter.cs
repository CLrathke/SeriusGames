using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Constrói a malha da nuvem de pontos da Avenida Paulista a partir do binário
/// decimado paulista.bin. Cada ponto é um quad que o shader transforma em
/// billboard circular com a cor original do scan (KHR_materials_unlit).
/// </summary>
public static class PaulistaPointCloudImporter
{
    private const string BinPath = "Assets/Urban/Models/Paulista/paulista.bin";
    private const string MeshPath = "Assets/Urban/Models/Paulista/PaulistaPointCloud.asset";
    private const string MatPath = "Assets/Urban/Models/Paulista/PaulistaPointCloud.mat";

    [MenuItem("Tools/EXOWORLD/Construir nuvem de pontos da Paulista")]
    public static void Construir()
    {
        byte[] dados = File.ReadAllBytes(BinPath);
        using (var ms = new MemoryStream(dados))
        using (var br = new BinaryReader(ms))
        {
            var magia = new string(br.ReadChars(4));
            if (magia != "PCCL")
            {
                Debug.LogError("[PAULISTA] Arquivo inválido: " + magia);
                return;
            }

            int quantidade = br.ReadInt32();
            float tamanhoPonto = br.ReadSingle();
            int vertsPorPonto = 4;
            int totalVerts = quantidade * vertsPorPonto;

            var pos = new Vector3[totalVerts];
            var uv = new Vector2[totalVerts];
            var cor = new Color[totalVerts];

            for (int i = 0; i < totalVerts; i++)
            {
                float x = br.ReadSingle(), y = br.ReadSingle(), z = br.ReadSingle();
                float u = br.ReadSingle(), v = br.ReadSingle();
                float r = br.ReadSingle(), g = br.ReadSingle(), b = br.ReadSingle();
                pos[i] = new Vector3(x, y, z);
                uv[i] = new Vector2(u, v);
                cor[i] = new Color(r, g, b, 1f);
            }

            var indices = new int[quantidade * 6];
            for (int i = 0; i < indices.Length; i++) indices[i] = br.ReadInt32();

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "PaulistaPointCloud" };
                AssetDatabase.CreateAsset(mesh, MeshPath);
            }
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32; // mais de 65 mil vertices
            mesh.vertices = pos;
            mesh.uv = uv;
            mesh.colors = cor;
            mesh.triangles = indices;

            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            for (int i = 0; i < quantidade; i++)
                bounds.Encapsulate(pos[i * vertsPorPonto]);
            bounds.Expand(tamanhoPonto * 2f);
            mesh.bounds = bounds;
            EditorUtility.SetDirty(mesh);

            var shader = Shader.Find("ExoWorld/Paulista Point Cloud");
            if (shader == null)
            {
                Debug.LogError("[PAULISTA] Shader 'ExoWorld/Paulista Point Cloud' não encontrado.");
                return;
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "PaulistaPointCloud" };
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            mat.shader = shader;
            mat.SetFloat("_PointSize", tamanhoPonto);
            mat.SetFloat("_MinPixel", 1f);
            mat.SetFloat("_MaxPixel", 18f);
            mat.SetFloat("_Brightness", 1f);
            mat.SetFloat("_Saturation", 1.05f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            Debug.Log("[PAULISTA] Nuvem construída: " + quantidade + " pontos, " +
                      totalVerts + " vértices, " + indices.Length / 3 + " triângulos. " +
                      "Bounds=" + bounds.size);
        }
    }
}
