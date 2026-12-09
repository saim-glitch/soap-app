using UnityEngine;
using UnityEngine.Rendering;

namespace SoapStudio
{
    /// <summary>The room: table, backdrop and light. Colours and ambience come from worlds.json.</summary>
    public sealed class WorldView : MonoBehaviour
    {
        Light sun;
        Camera cam;
        Material tableMaterial, edgeMaterial, backdropMaterial;
        MeshFilter backdrop;
        string currentWorld;

        public void Init(Camera camera)
        {
            cam = camera;

            var lightGo = new GameObject("Sun");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
            sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.6f;

            tableMaterial = Materials.Plain(Color.white, 0.25f, 0.1f);
            edgeMaterial = Materials.Plain(Color.white, 0.2f, 0.1f);

            var table = NewMesh("Table", MeshLib.UnitBox, tableMaterial);
            table.localPosition = new Vector3(0f, -0.1f, 0.6f);
            table.localScale = new Vector3(7f, 0.2f, 8f);
            table.gameObject.AddComponent<BoxCollider>();

            // A raised mat under the soap gives the table a little shape.
            var mat = NewMesh("Mat", MeshLib.UnitCylinder, edgeMaterial);
            mat.localPosition = new Vector3(0f, 0.004f, 0f);
            mat.localScale = new Vector3(3.4f, 0.008f, 4.2f);
            mat.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            backdropMaterial = Materials.Fx(false, Materials.White, (int)RenderQueue.Background);
            var back = new GameObject("Backdrop");
            back.transform.SetParent(cam.transform, false);
            back.transform.localPosition = new Vector3(0f, 0f, 40f);
            back.transform.localScale = new Vector3(120f, 80f, 1f);
            backdrop = back.AddComponent<MeshFilter>();
            var mr = back.AddComponent<MeshRenderer>();
            mr.sharedMaterial = backdropMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        Transform NewMesh(string objectName, Mesh mesh, Material material)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.receiveShadows = true;
            return go.transform;
        }

        public void Apply(WorldDef world)
        {
            if (world == null || world.id == currentWorld) return;
            currentWorld = world.id;
            Color table = ColorUtil.Hex(world.tableColor), edge = ColorUtil.Hex(world.tableEdgeColor);
            Recolor(tableMaterial, table);
            Recolor(edgeMaterial, edge);
            sun.color = ColorUtil.Hex(world.lightColor);
            sun.intensity = world.lightIntensity;
            Color ambient = ColorUtil.Hex(world.ambientColor);
            Shader.SetGlobalColor(Materials.SoapAmbientId, ambient * 0.55f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            Color top = ColorUtil.Hex(world.bgTop), bottom = ColorUtil.Hex(world.bgBottom);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bottom;
            if (backdrop.sharedMesh != null) Destroy(backdrop.sharedMesh);
            backdrop.sharedMesh = MeshLib.GradientQuad(bottom.linear, top.linear); // vertex colours are not converted by the shader
            if (Game.Audio != null) Game.Audio.SetAmbience(world.ambience);
        }

        static void Recolor(Material m, Color c)
        {
            for (int i = 0; i < 5; i++) m.SetColor("_Layer" + i, c);
            m.SetColor("_SSSColor", Color.Lerp(c, Color.white, 0.5f));
        }
    }
}
