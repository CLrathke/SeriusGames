#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Linq;
public static class DiagnosticoCronometro
{
    const string Cena = "Assets/VR_Cross/Scenes/Cena_Corredor.unity";
    [MenuItem("VR_Cross/Diagnostico cronometro")]
    public static void Run()
    {
        var cena = EditorSceneManager.OpenScene(Cena);
        var tudo = cena.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToList();
        var rig = tudo.First(t=>t.name=="XR Origin (VR)");
        var cron = tudo.Select(t=>t.GetComponent<CorridaCronometro>()).First(c=>c!=null);
        var tipo = typeof(CorridaCronometro);
        var fUltimo = tipo.GetField("ultimoZ", BindingFlags.Instance|BindingFlags.NonPublic);
        var fEstado = tipo.GetField("estado", BindingFlags.Instance|BindingFlags.NonPublic);
        var upd = tipo.GetMethod("Update", BindingFlags.Instance|BindingFlags.NonPublic);
        Debug.Log("[DIAG] zFaixa=" + cron.zFaixa + " rig.z=" + rig.position.z + " ultimoZ=" + fUltimo.GetValue(cron));
        void Mover(float z){ rig.position=new Vector3(0,rig.position.y,z); upd.Invoke(cron,null); Debug.Log("[DIAG] z=" + z + " estado=" + fEstado.GetValue(cron) + " ultimoZ=" + fUltimo.GetValue(cron)); }
        var pos=rig.position;
        Mover(-0.5f);
        Mover(1.5f);
        Mover(6f);
        Mover(0.5f);
        Mover(-0.5f);
        Mover(1.5f);
        rig.position=pos;
        Debug.Log("[DIAG] fim");
    }
}
#endif
