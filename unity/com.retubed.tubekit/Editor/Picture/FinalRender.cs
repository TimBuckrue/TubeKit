// Drawing a camera with finished shaders.
//
// The first draw of a shader variant is not to be trusted. Unity compiles the variant when it is first drawn, and that
// draw either uses a stand-in (a background compile) or runs before the material's values reach the shader (measured
// in Unity 6000.3: a new material on a shader not drawn before comes out with a black base color, and the next draw is
// right). ShaderUtil.allowAsyncCompilation does not reach a render pipeline's own draws. So every picture is drawn
// twice: once to make Unity compile, then, after any background compiles are done, once for the picture.
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TubeKit.Unity.Editor
{
    internal static class FinalRender
    {
        /// <summary>the longest wait for shader compiles, in seconds</summary>
        internal const double MaxWait = 30.0;

        /// <summary>how long the last Draw waited for compiles, in seconds (0: nothing was compiling)</summary>
        internal static double LastWait;

        /// <summary>Draws the camera into rt twice, waiting between the two for any shader compiles the first one started.</summary>
        internal static void Draw(Camera cam, RenderTexture rt)
        {
            LastWait = 0.0;
            Once(cam, rt);
            if (ShaderUtil.anythingCompiling)
            {
                double start = EditorApplication.timeSinceStartup;
                while (ShaderUtil.anythingCompiling && EditorApplication.timeSinceStartup - start < MaxWait)
                    System.Threading.Thread.Sleep(10);
                LastWait = EditorApplication.timeSinceStartup - start;
            }
            Once(cam, rt);
        }

        static void Once(Camera cam, RenderTexture rt)
        {
            var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            else
            {
                var was = cam.targetTexture;
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = was;
            }
        }
    }
}
