using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using static DigitalHuman.StudioColors;

namespace DigitalHuman.Editor {
    // Only modify Unity's temporary player scene. Never serialize deployment settings into source assets.
    public sealed class PortraitConnection : UnityEditor.Build.IProcessSceneWithReport {
        public int callbackOrder => 0;
        public void OnProcessScene(Scene scene, BuildReport report) {
            if(report==null || scene.path!=PortraitBuilder.ScenePath)return;
            string profile=PortraitStudio.LocalProfile();
            foreach(var root in scene.GetRootGameObjects())
                foreach(var portrait in root.GetComponentsInChildren<PortraitStudio>(true))
                    portrait.knowledgeProfile=profile;
            Debug.Log(string.IsNullOrEmpty(profile)?"Prism connection: local":"Prism connection: LAN HTTPS");
        }
    }

    public static class PortraitBuilder {
        const string Root="Assets/HotFix/BusinessLogic/DigitalHuman/";
        public const string ScenePath=Root+"_Resources/Portrait.unity";
        static Vector3[] Vectors(BinaryReader r,int n) {
            var data=new Vector3[n];
            for(int j=0;j<n;j++) data[j]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            return data;
        }
        static T Save<T>(T value,string path) where T:UnityEngine.Object {
            T old=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!old){AssetDatabase.CreateAsset(value,path);return value;}
            EditorUtility.CopySerialized(value,old);EditorUtility.SetDirty(old);
            UnityEngine.Object.DestroyImmediate(value);
            return old;
        }
        [MenuItem("GNM/Bake portrait meshes")]
        public static void Rebuild() { Bake(); }
        static Mesh[] Bake() {
            using var r=new BinaryReader(File.OpenRead(Root+"Editor/Heads.bin"));
            int n=r.ReadInt32(), count=r.ReadInt32(), ids=r.ReadInt32(), shapes=r.ReadInt32();
            if(n!=17821 || shapes!=68 || ids!=3 || count!=101364)throw new InvalidDataException();
            var tris=new int[count];
            for(int j=0;j<count;j++)tris[j]=r.ReadInt32();
            var meshes=new Mesh[ids];
            for(int k=0;k<ids;k++){
                var m=meshes[k]=new Mesh{name="GNM_"+k,vertices=Vectors(r,n),triangles=tris};
                var uv=new Vector2[n];
                for(int j=0;j<n;j++)uv[j]=new Vector2(r.ReadSingle(),r.ReadSingle());
                m.uv=uv;
                var c=new Color32[n];
                for(int j=0;j<n;j++)c[j]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
                m.colors32=c;m.RecalculateNormals();m.RecalculateBounds();
                var tan=new Vector4[n];var normals=m.normals;
                for(int j=0;j<n;j++){
                    var dir=Vector3.Cross(Vector3.up,normals[j]).normalized;
                    tan[j]=new Vector4(dir.x,dir.y,dir.z,1);
                }
                m.tangents=tan;
            }
            var tmp=new Mesh{vertices=meshes[0].vertices,triangles=tris};
            var positions=new Vector3[n];
            for(int s=0;s<shapes;s++){
                string name=Encoding.ASCII.GetString(r.ReadBytes(32)).TrimEnd('\0');
                var delta=Vectors(r,n);
                foreach(var mesh in meshes){
                    var verts=mesh.vertices;
                    for(int j=0;j<n;j++)positions[j]=verts[j]+delta[j];
                    tmp.vertices=positions;tmp.RecalculateNormals();
                    var dn=tmp.normals;var normals=mesh.normals;
                    for(int j=0;j<n;j++)dn[j]=delta[j].sqrMagnitude==0?Vector3.zero:dn[j]-normals[j];
                    mesh.AddBlendShapeFrame(name,100,delta,dn,null);
                }
            }
            UnityEngine.Object.DestroyImmediate(tmp);
            for(int k=0;k<ids;k++)meshes[k]=Save(meshes[k],Root+"_Art/Head"+k+".asset");
            AssetDatabase.SaveAssets();
            return meshes;
        }
        internal static Material Mat(string name,string shader,string color){
            var m=new Material(Shader.Find(shader)){name=name};
            if(m.HasProperty("_Color"))m.color=Hex(color);
            return Save(m,Root+"_Art/"+name+".mat");
        }
        [MenuItem("GNM/Create portrait scene")]
        public static void Create(){
            if(File.Exists(ScenePath)) throw new InvalidOperationException("Portrait.unity already exists");
            var meshes=Bake();
            var previous=SceneManager.GetActiveScene();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try {
                var director=new GameObject("Portrait Studio").AddComponent<PortraitStudio>();
                director.heads=meshes;
                director.uiFont=AssetDatabase.LoadAssetAtPath<Font>(Root+"_Art/PrismUI.ttf");
                director.model=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"_Resources/Config/FaceLandmarker.bytes");
                var camera=new GameObject("Portrait Camera",typeof(AudioListener)).AddComponent<Camera>();
                camera.tag="MainCamera";camera.orthographic=true;camera.orthographicSize=.216f;
                camera.nearClipPlane=.01f;camera.farClipPlane=3;
                camera.transform.position=new Vector3(0,.255f,-.8f);
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Hex("0c1828");
                Light Lamp(string name,Vector3 rot,string rgb,float power){
                    var l=new GameObject(name).AddComponent<Light>();l.type=LightType.Directional;
                    l.transform.rotation=Quaternion.Euler(rot);l.color=Hex(rgb);l.intensity=power;
                    l.renderMode=LightRenderMode.ForcePixel;return l;
                }
                director.key=Lamp("Softbox",new Vector3(24,36,0),"fff1dc",1);
                director.edge=Lamp("Edge",new Vector3(5,-125,0),"51f8f2",1.18f);
                Lamp("Fill",new Vector3(-14,-29,0),"b1c2ef",.38f);
                var pivot=new GameObject("Neck").transform;
                pivot.localPosition=Vector3.up*.154f;
                var head=director.face=new GameObject("GNM OpenXR Head").AddComponent<SkinnedMeshRenderer>();
                head.transform.SetParent(pivot,true);
                head.sharedMesh=meshes[0];head.sharedMaterial=Mat("Ceramic","GNM/Porcelain","ffffff");
                head.updateWhenOffscreen=true;
                Renderer Prop(string label,PrimitiveType type,Vector3 pos,Vector3 scale,Material mat){
                    var obj=GameObject.CreatePrimitive(type);obj.name=label;
                    UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
                    obj.transform.position=pos;obj.transform.localScale=scale;
                    var rr=obj.GetComponent<Renderer>(); rr.sharedMaterial=mat;return rr;
                }
                director.backdrop=Prop("Cyclorama",PrimitiveType.Quad,new Vector3(0,.255f,.39f),new Vector3(1.728f,.432f,1),Mat("Sky","GNM/Horizon","ffffff"));
                var suit=Mat("Carbon","Standard","142136");
                var band=Mat("Band","Standard","375069");
                var strip=Mat("Stripe","Unlit/Color","67dfcc");
                Prop("Shoulders",PrimitiveType.Sphere,new Vector3(0,.021f,0),new Vector3(.426f,.213f,.282f),suit);
                Prop("Collar",PrimitiveType.Cylinder,new Vector3(0,.129f,0),new Vector3(.188f,.029f,.212f),band);
                Prop("Piping",PrimitiveType.Cylinder,new Vector3(0,.151f,0),new Vector3(.193f,.001f,.208f),strip);
                Prop("Lapels",PrimitiveType.Cylinder,new Vector3(0,.116f,0),new Vector3(.205f,.011f,.218f),suit);
                EditorSceneManager.SaveScene(scene,ScenePath);
                AssetDatabase.SaveAssets();
            } finally {
                SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);
            }
        }
#if UNITY_ANDROID
        // Splash settings are shared by all platforms in the build workspace.
        sealed class SavedSplash : IDisposable
        {
            readonly bool show=PlayerSettings.SplashScreen.show, unity=PlayerSettings.SplashScreen.showUnityLogo,
                blur=PlayerSettings.SplashScreen.blurBackgroundImage;
            readonly Sprite image=PlayerSettings.SplashScreen.background;
            readonly Color color=PlayerSettings.SplashScreen.backgroundColor;
            readonly float opacity=PlayerSettings.SplashScreen.overlayOpacity;
            readonly PlayerSettings.SplashScreenLogo[] logos=PlayerSettings.SplashScreen.logos;
            readonly PlayerSettings.SplashScreen.AnimationMode animation=PlayerSettings.SplashScreen.animationMode;
            readonly PlayerSettings.SplashScreen.DrawMode draw=PlayerSettings.SplashScreen.drawMode;
            readonly PlayerSettings.SplashScreen.UnityLogoStyle style=PlayerSettings.SplashScreen.unityLogoStyle;

            public void Dispose()
            {
                PlayerSettings.SplashScreen.background=image;
                PlayerSettings.SplashScreen.backgroundColor=color;
                PlayerSettings.SplashScreen.blurBackgroundImage=blur;
                PlayerSettings.SplashScreen.animationMode=animation;
                PlayerSettings.SplashScreen.unityLogoStyle=style;
                PlayerSettings.SplashScreen.drawMode=draw;
                PlayerSettings.SplashScreen.logos=logos;
                PlayerSettings.SplashScreen.showUnityLogo=unity;
                PlayerSettings.SplashScreen.overlayOpacity=opacity;
                PlayerSettings.SplashScreen.show=show;
            }
        }

        static void ApplyAndroidArtwork()
        {
            const string art=Root+"_Art/Branding/";
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>(art+"DigitalHumanIcon.png");
            var backing=AssetDatabase.LoadAssetAtPath<Texture2D>(art+"Midnight.asset");
            var launch=AssetDatabase.LoadAssetAtPath<Sprite>(art+"DigitalHumanLaunch.png");
            if(!icon || !backing || !launch)throw new InvalidOperationException("Missing Android artwork in "+art);

            var android=UnityEditor.Build.NamedBuildTarget.Android;
            void Assign(PlatformIconKind kind,params Texture2D[] layers)
            {
                var slots=PlayerSettings.GetPlatformIcons(android,kind);
                if(slots.Length==0)throw new InvalidOperationException("Missing icon slots: "+kind);
                foreach(var slot in slots)slot.SetTextures(layers);
                PlayerSettings.SetPlatformIcons(android,kind,slots);
                Debug.Log($"Prism Android: {kind} x {slots.Length}");
            }
            Assign(UnityEditor.Android.AndroidPlatformIconKind.Legacy,icon);
            Assign(UnityEditor.Android.AndroidPlatformIconKind.Round,icon);
            Assign(UnityEditor.Android.AndroidPlatformIconKind.Adaptive,backing,icon);

            // Use the native splash sequence. The title is in the art, leaving the bottom for Unity.
            PlayerSettings.SplashScreen.show=true;
            PlayerSettings.SplashScreen.backgroundColor=new Color32(3,16,46,255);
            PlayerSettings.SplashScreen.background=launch;
            PlayerSettings.SplashScreen.blurBackgroundImage=false;
            PlayerSettings.SplashScreen.animationMode=PlayerSettings.SplashScreen.AnimationMode.Static;
            PlayerSettings.SplashScreen.unityLogoStyle=PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
            PlayerSettings.SplashScreen.drawMode=PlayerSettings.SplashScreen.DrawMode.UnityLogoBelow;
            PlayerSettings.SplashScreen.logos=new[]{PlayerSettings.SplashScreenLogo.Create(2f,null)};
            bool pro=Application.HasProLicense();
            if(pro)PlayerSettings.SplashScreen.showUnityLogo=false;
            PlayerSettings.SplashScreen.overlayOpacity=pro?0f:0.5f;
            Debug.Log($"Prism Android: {launch.name}, Unity logo={PlayerSettings.SplashScreen.showUnityLogo}");
        }
#endif
        public static void Build(){
            bool android=EditorUserBuildSettings.activeBuildTarget==BuildTarget.Android;
            PlayerSettings.productName="Prism Portrait";
            PlayerSettings.companyName="Prism Studio";
            PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=720;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
            if(android) {
                PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android,"com.prismstudio.portrait");
                PlayerSettings.Android.forceInternetPermission=true;
                PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel26;
                PlayerSettings.Android.targetSdkVersion=AndroidSdkVersions.AndroidApiLevel34;
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android,ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
                EditorUserBuildSettings.buildAppBundle=false;
            }
            var output=android?"../Builds/Android/Prism.apk":"../Builds/Windows/Prism.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
#if UNITY_ANDROID
            using var savedSplash=new SavedSplash();
            if(android)ApplyAndroidArtwork();
#endif
            var result=BuildPipeline.BuildPlayer(new[]{ScenePath},output,
                android?BuildTarget.Android:BuildTarget.StandaloneWindows64,BuildOptions.None);
            if(result.summary.result!=BuildResult.Succeeded)throw new Exception(result.summary.result.ToString());
        }
    }
}
