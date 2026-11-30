using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Mumi.SampleMultiplayer
{
    // Camera-specific mask and screen-space edge, including arbitrary small inspection regions.
    public sealed class InspectionOutlineFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader maskShader;
        [SerializeField] private Shader outlineShader;
        private Material maskMaterial, outlineMaterial;
        private OutlinePass pass;

        public override void Create()
        {
            CoreUtils.Destroy(maskMaterial); CoreUtils.Destroy(outlineMaterial);
            if (maskShader == null || outlineShader == null) return;
            maskMaterial = CoreUtils.CreateEngineMaterial(maskShader);
            outlineMaterial = CoreUtils.CreateEngineMaterial(outlineShader);
            pass = new OutlinePass(maskMaterial, outlineMaterial);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (pass == null || renderingData.cameraData.cameraType != CameraType.Game) return;
            var camera = renderingData.cameraData.camera;
            var discovery = camera.GetComponentInParent<PlayerDiscovery>();
            var player = camera.GetComponentInParent<SampleNetworkPlayer>();
            if (discovery == null || player == null || !player.IsOwner || !player.IsSpawned || player.IsMenuOpen) return;
            if (camera != discovery.InspectionCamera || discovery.FocusedTarget == null) return;
            pass.Target = discovery.FocusedTarget;
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(maskMaterial); CoreUtils.Destroy(outlineMaterial);
        }

        private sealed class OutlinePass : ScriptableRenderPass
        {
            public InspectableObject Target;
            private readonly Material maskMaterial, outlineMaterial;
            private static Mesh cube, sphere, capsule;
            private struct Draw
            {
                public Renderer renderer;
                public Mesh mesh;
                public Matrix4x4 matrix;
                public int submeshes;
            }
            private sealed class MaskData { public Draw[] draws; public Material material; }
            private sealed class EdgeData { public TextureHandle mask; public Material material; public Color color; public float width; public Vector4 texel; }

            public OutlinePass(Material mask, Material outline)
            {
                maskMaterial = mask; outlineMaterial = outline;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                if (Target == null || !Target.isActiveAndEnabled) return;
                var draws = Collect(Target);
                if (draws.Length == 0) return;
                var resources = frameData.Get<UniversalResourceData>();
                var camera = frameData.Get<UniversalCameraData>();
                var descriptor = camera.cameraTargetDescriptor;
                descriptor.depthBufferBits = 0; descriptor.msaaSamples = 1;
                descriptor.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;
                var mask = UniversalRenderer.CreateRenderGraphTexture(graph, descriptor, "Inspection Mask", true);
                using (var builder = graph.AddRasterRenderPass<MaskData>("Inspection visible region mask", out var data))
                {
                    data.draws = draws; data.material = maskMaterial;
                    builder.SetRenderAttachment(mask, 0);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderFunc((MaskData d, RasterGraphContext context) =>
                    {
                        foreach (var draw in d.draws)
                            for (int submesh = 0; submesh < draw.submeshes; submesh++)
                                if (draw.renderer != null) context.cmd.DrawRenderer(draw.renderer, d.material, submesh, 0);
                                else context.cmd.DrawMesh(draw.mesh, draw.matrix, d.material, submesh, 0);
                    });
                }
                using (var builder = graph.AddRasterRenderPass<EdgeData>("Inspection outline", out var data))
                {
                    data.mask = mask; data.material = outlineMaterial; data.color = Target.HighlightColor; data.width = Target.OutlineWidth;
                    data.texel = new Vector4(1f / descriptor.width, 1f / descriptor.height, descriptor.width, descriptor.height);
                    builder.UseTexture(mask, AccessFlags.Read);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc((EdgeData d, RasterGraphContext context) =>
                    {
                        d.material.SetColor("_OutlineColor", d.color); d.material.SetFloat("_OutlineWidth", d.width);
                        d.material.SetVector("_MaskTexelSize", d.texel);
                        Blitter.BlitTexture(context.cmd, d.mask, new Vector4(1, 1, 0, 0), d.material, 0);
                    });
                }
            }

            private static Draw[] Collect(InspectableObject target)
            {
                var draws = new List<Draw>();
                var regions = target.HighlightRegions;
                // Explicit regions take precedence. Never silently fall back to a whole body.
                if (regions != null && regions.Length > 0)
                {
                    foreach (var region in regions)
                    {
                        if (region == null || !region.gameObject.activeInHierarchy || !region.enabled) continue;
                        Mesh mesh = null; var matrix = region.transform.localToWorldMatrix;
                        if (region is BoxCollider box)
                        {
                            mesh = Primitive(ref cube, PrimitiveType.Cube);
                            matrix *= Matrix4x4.TRS(box.center, Quaternion.identity, box.size);
                        }
                        else if (region is SphereCollider ball)
                        {
                            mesh = Primitive(ref sphere, PrimitiveType.Sphere);
                            matrix *= Matrix4x4.TRS(ball.center, Quaternion.identity, Vector3.one * ball.radius * 2);
                        }
                        else if (region is CapsuleCollider pill)
                        {
                            mesh = Primitive(ref capsule, PrimitiveType.Capsule);
                            var rotation = pill.direction == 0 ? Quaternion.Euler(0, 0, 90) : pill.direction == 2 ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
                            matrix *= Matrix4x4.TRS(pill.center, rotation, new Vector3(pill.radius * 2, pill.height / 2, pill.radius * 2));
                        }
                        else if (region is MeshCollider surface) mesh = surface.sharedMesh;
                        if (mesh != null) draws.Add(new Draw { mesh = mesh, matrix = matrix, submeshes = mesh.subMeshCount });
                    }
                }
                else
                {
                    foreach (var renderer in target.HighlightRenderers)
                    {
                        if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                        Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                        if (mesh != null) draws.Add(new Draw { renderer = renderer, submeshes = mesh.subMeshCount });
                    }
                }
                return draws.ToArray();
            }

            private static Mesh Primitive(ref Mesh cached, PrimitiveType type)
            {
                if (cached != null) return cached;
                var go = GameObject.CreatePrimitive(type);
                go.SetActive(false);
                go.hideFlags = HideFlags.HideAndDontSave;
                cached = go.GetComponent<MeshFilter>().sharedMesh;
                if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
                return cached;
            }
        }
    }
}
