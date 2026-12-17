using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ForgottenTemple.EditorTools
{
    /// <summary>Dumps the world-space bounds of every third-party prefab so level layout can be snapped to real sizes.</summary>
    public static class AssetProbe
    {
        [MenuItem("Forgotten Temple/Debug/Probe Prefab Bounds")]
        public static void Probe()
        {
            var sb = new StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/ThirdParty" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) { sb.AppendLine($"{path}|NO_RENDERER"); continue; }
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                int cols = go.GetComponentsInChildren<Collider>().Length;
                var mats = new StringBuilder();
                foreach (var r in rs) foreach (var m in r.sharedMaterials) mats.Append(m ? m.shader.name : "NULL").Append(',');
                sb.AppendLine($"{path}|c={b.center}|s={b.size}|cols={cols}|{mats}");
            }
            File.WriteAllText("Logs/prefab_bounds.txt", sb.ToString());
            Debug.Log("Probe written");
        }
    }
}
