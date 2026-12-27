using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public sealed class RidgeVolumetricLights : ScriptableRendererFeature
{
    [SerializeField] Shader shader;
    [SerializeField, Range(0, .15f)] float scattering = .045f;
    [SerializeField, Range(1, 12)] int maxLights = 8;

    Material material;
    BeamPass pass;

    public override void Create()
    {
        CoreUtils.Destroy(material);
        material = shader ? CoreUtils.CreateEngineMaterial(shader) : null;
        pass = material ? new BeamPass(material) : null;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
    {
        var camera = data.cameraData.camera;
        if (pass == null || scattering <= 0 || !RenderSettings.fog || camera.cameraType != CameraType.Game ||
            data.cameraData.renderType != CameraRenderType.Base || camera.orthographic ||
            !camera.TryGetComponent<R33Race>(out var race) || !race.isActiveAndEnabled)
            return;

        pass.Scattering = scattering * .25f;
        pass.MaxLights = maxLights;
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

    sealed class BeamPass : ScriptableRenderPass
    {
        static readonly int LightPositionRange = Shader.PropertyToID("_BeamPositionRange");
        static readonly int LightDirectionOuter = Shader.PropertyToID("_BeamDirectionOuter");
        static readonly int LightColorInner = Shader.PropertyToID("_BeamColorInner");
        static readonly int FogDensity = Shader.PropertyToID("_BeamFogDensity");
        readonly Material material;
        readonly Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        readonly MaterialPropertyBlock properties = new();

        public float Scattering { private get; set; }
        public int MaxLights { private get; set; }

        sealed class Inputs
        {
            public NativeArray<VisibleLight> lights;
            public Material material;
            public MaterialPropertyBlock properties;
            public Mesh cube;
            public float scattering;
            public float fogDensity;
            public int maxLights;
        }

        sealed class CompositeInputs
        {
            public TextureHandle lighting;
            public Material material;
        }

        public BeamPass(Material material)
        {
            this.material = material;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            var lights = frame.Get<UniversalLightData>().visibleLights;
            if (!resources.cameraDepthTexture.IsValid() || lights.Length == 0)
                return;

            var cameraColor = resources.activeColorTexture;
            var desc = graph.GetTextureDesc(cameraColor);
            desc.name = "Ridge shared mist lighting";
            desc.colorFormat = GraphicsFormat.R16G16B16A16_SFloat;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.clearBuffer = true;
            desc.clearColor = Color.clear;
            var lighting = graph.CreateTexture(desc);
            RecordLighting(graph, resources.cameraDepthTexture, lighting, lights);

            using var composite = graph.AddRasterRenderPass<CompositeInputs>("Ridge mist composite", out var blend);
            blend.lighting = lighting;
            blend.material = material;
            composite.UseTexture(lighting);
            composite.SetRenderAttachment(cameraColor, 0, AccessFlags.ReadWrite);
            composite.SetRenderFunc(static (CompositeInputs input, RasterGraphContext context) =>
                Blitter.BlitTexture(context.cmd, input.lighting, new Vector4(1, 1, 0, 0), input.material, 1));
        }

        void RecordLighting(RenderGraph graph, TextureHandle depth, TextureHandle lighting, NativeArray<VisibleLight> lights)
        {
            using var builder = graph.AddRasterRenderPass<Inputs>("Ridge volumetric spotlights", out var input);
            input.lights = lights;
            input.material = material;
            input.cube = cube;
            input.properties = properties;
            input.scattering = Scattering;
            input.fogDensity = RenderSettings.fog ? RenderSettings.fogDensity : 0f;
            input.maxLights = MaxLights;
            builder.UseTexture(depth);
            builder.SetRenderAttachment(lighting, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (Inputs beam, RasterGraphContext context) =>
            {
                int drawn = 0;
                foreach (var visible in beam.lights)
                {
                    if (drawn >= beam.maxLights)
                        break;
                    var light = visible.light;
                    if (visible.lightType != LightType.Spot || !light || light.intensity <= 0)
                        continue;

                    Vector3 position = visible.localToWorldMatrix.GetColumn(3);
                    Vector3 forward = ((Vector3)visible.localToWorldMatrix.GetColumn(2)).normalized;
                    Vector3 up = visible.localToWorldMatrix.GetColumn(1);
                    bool lowBeam = R33Lamps.IsLowBeam(light);
                    float range = Mathf.Min(visible.range, lowBeam ? 40f : 28f);
                    float halfAngle = visible.spotAngle * Mathf.Deg2Rad * .5f;
                    float inner = Mathf.Cos(light.innerSpotAngle * Mathf.Deg2Rad * .5f);
                    float width = 2f * range * Mathf.Sin(halfAngle);
                    var box = Matrix4x4.TRS(position + forward * (range * .5f),
                        Quaternion.LookRotation(forward, up), new Vector3(width, width, range));
                    // Low beams need clear road illumination with only a faint cone in the air.
                    float strength = lowBeam ? .167f : Mathf.Min(2f, Mathf.Sqrt(light.intensity / 165f));
                    Color color = light.color.linear * (beam.scattering * strength);

                    beam.properties.SetVector(LightPositionRange, new Vector4(position.x, position.y, position.z, range));
                    beam.properties.SetVector(LightDirectionOuter, new Vector4(forward.x, forward.y, forward.z, Mathf.Cos(halfAngle)));
                    beam.properties.SetVector(LightColorInner, new Vector4(color.r, color.g, color.b, inner));
                    beam.properties.SetFloat(FogDensity, beam.fogDensity);
                    context.cmd.DrawMesh(beam.cube, box, beam.material, 0, 0, beam.properties);
                    drawn++;
                }
            });
        }
    }
}
