using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static UnityEngine.Mathf;

namespace DigitalHuman.Editor
{
    // Model in millimetres, in the same bind space as Heads.bin. Only the baked assets ship.
    public static class PresenterBuilder
    {
        const string Art = "Assets/HotFix/BusinessLogic/DigitalHuman/_Art/";
        const float Tau = 2 * PI;
        static float Round(float x, float power) => Sign(x) * Pow(Abs(x), power);
        static Color Tone(string rgb, float finish = 0)
        {
            ColorUtility.TryParseHtmlString("#" + rgb, out var c);
            c.a = finish;
            return c;
        }
        sealed class Surface
        {
            readonly List<Vector3> points = new List<Vector3>();
            readonly List<int> triangles = new List<int>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color32> colors = new List<Color32>();

            public void Patch(int cols, int rows, Color tint, Func<float,float,Vector3> sample,
                float repeat = 1, bool closed = false)
            {
                int first = points.Count;
                for (int j=0; j<=rows; j++)
                for (int i=0; i<=cols; i++)
                {
                    float u = (float)i/cols, v = (float)j/rows;
                    points.Add(sample(u,v)*.001f);
                    uv.Add(new Vector2(u*repeat,v));
                    colors.Add(tint);
                    if (i==cols || j==rows) continue;
                    int a = first + j*(cols+1) + i, b = a + cols+1;
                    triangles.Add(a); triangles.Add(b); triangles.Add(a+1);
                    triangles.Add(a+1); triangles.Add(b); triangles.Add(b+1);
                }
                if (closed)
                    for (int j=0; j<=rows; j++) seams.Add((first+j*(cols+1),cols));
            }
            readonly List<(int,int)> seams = new List<(int,int)>();
            public void Oval(Color c,Vector3 origin,Vector3 radius,int seg=24)
            {
                Patch(seg,16,c,(u,v)=>{
                    float a = u*Tau, b = (v-.5f)*PI;
                    return origin+Vector3.Scale(radius,new Vector3(Sin(a)*Cos(b),Sin(b),-Cos(a)*Cos(b)));
                }, Tau,true);
            }
            public Mesh Finish(string label)
            {
                string path = Art+label+".asset";
                // Refresh the live GPU buffers as well as the serialized mesh when re-baking.
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool create = !mesh;
                if (create) mesh = new Mesh { name = label };
                else mesh.Clear();
                mesh.SetVertices(points);
                mesh.SetTriangles(triangles,0);
                mesh.SetUVs(0,uv);
                mesh.SetColors(colors);
                mesh.RecalculateNormals();
                var normals = mesh.normals;
                foreach(var (i,n) in seams)
                    normals[i] = normals[i+n] = (normals[i]+normals[i+n]).normalized;
                mesh.normals = normals;
                mesh.RecalculateTangents();
                if (create) AssetDatabase.CreateAsset(mesh,path);
                else EditorUtility.SetDirty(mesh);
                mesh.UploadMeshData(false);
                return mesh;
            }
        }

        static Mesh Hair(int id)
        {
            var mesh = new Surface();
            Color baseColor = Tone(new[]{"512b25","251d23","463c39"}[id]);
            float rx = new[]{87,88,88}[id], rz = new[]{104,112,107}[id];
            float cz = new[]{30,19,27}[id], ry = new[]{114,112,118}[id];
            float part = id==0 ? -.44f : .52f;
            Vector3 Cap(float a,float t,float lift,float turn=0)
            {
                float d = Abs(a);
                float edge = 354 + 6*Cos(4*a+.5f) + 4*Sin(a*8)
                    - 24*SmoothStep(0,1,InverseLerp(.45f,1.14f,d))
                    - 43*Exp(-Pow((d-1.26f)/.135f,2))
                    - 26*SmoothStep(0,1,InverseLerp(1.21f,1.55f,d))
                    - 70*SmoothStep(0,1,InverseLerp(1.7f,2.32f,d));
                float lat = LerpUnclamped(Asin((edge-310)/ry),PI*.5f,t);
                a += turn;
                float r = Pow(Max(.00001f,Cos(lat)),.84f);
                float wave = (id==1 ? 2.2f : .83f)*Sin(23*a+5*t)*Cos(21*t);
                float h = lift + wave*r;
                return new Vector3((rx+h)*Sin(a)*r,310+(ry+h)*Sin(lat),-cz-(rz+h)*Cos(a)*r);
            }
            mesh.Patch(144,38,baseColor*.74f,(u,v)=>Cap((u-.5f)*Tau,v,1.5f),Tau,true);
            mesh.Patch(144,4,baseColor*.64f,(u,v)=>Cap((u-.5f)*Tau,0,1.5f-18*(1-v)),Tau,true);
            // Broad overlapping locks follow a curved parting over the crown.
            for(int side=-1;side<=1;side+=2)
            {
                int count = id==1 ? 36 : 23;
                for(int k=0;k<count;k++)
                {
                    float f = (k+.5f)/count;
                    float span = PI-side*part;
                    float start = part+side*span*f;
                    float bias = Sin(k*31.95f+side);
                    float sweep = id==0 ? -.79f : id==1 ? .16f : .86f;
                    float height = id==2 ? 17 : id==1 ? 5 : 10;
                    mesh.Patch(9,30,baseColor*(1+.091f*bias),(u,t)=>{
                        float w = (u-.5f)*1.39f*span/count;
                        float turn = sweep*Sin(PI*t)*Cos(f*1.45f) + .033f*bias*Sin(t*Tau);
                        float volume = (.46f+.54f*Sin(PI*u))*height*(1-.48f*f)*(1+.16f*bias);
                        float extra = (id==1 ? .029f : .048f)*(.6f+.4f*bias);
                        float v = t-extra*Sin(PI*u)*(1-t);
                        float h = (volume*(.43f+.62f*Sin(t*PI))+.35f)*(1-Pow(t,4));
                        return Cap(start+w,v,h+1.5f,turn);
                    });
                }
            }
            if(id==0)
            {
                mesh.Oval(baseColor,new Vector3(0,318,75),new Vector3(66,68,57),48);
                for(int side=-1; side<=1; side+=2)
                {
                    mesh.Patch(20,32,baseColor,(u,v)=>{
                        float a = Tau*u, r = Pow(v,.62f);
                        return new Vector3(side*(77+6*Sin(6*v)+8*r*Sin(a)),224+113*v,-55-14*v-12*r*Cos(a));
                    },3,true);
                }
            }
            return mesh.Finish("Hair"+id);
        }

        // Profiles are (height, half width, depth). Share the chest profile with the shirt and lapels.
        static Vector2 Profile(Vector3[] rows, float y)
        {
            for (int j=1; j<rows.Length; j++)
            {
                if (rows[j].x<y && j<rows.Length-1) continue;
                var p = Vector3.Lerp(rows[j-1],rows[j],InverseLerp(rows[j-1].x,rows[j].x,y));
                return new Vector2(p.y,p.z);
            }
            throw new ArgumentException();
        }
        static Mesh Outfit(int id)
        {
            var mesh = new Surface();
            Color coat = Tone(new[]{"15595c","32476b","864133"}[id]);
            Color fold = Tone(new[]{"267579","465e85","ae5742"}[id]);
            Color shirt = Tone(new[]{"f2debd","19263b","34232c"}[id],.5f);
            Color trim = Tone(id==1 ? "b2d4e0" : "e9b775",1);
            float broad = id==0 ? .93f : 1;
            var chest = new Vector3[]{
                new Vector3(-350,171,116),new Vector3(-236,154,110),new Vector3(-150,161,119),
                new Vector3(-55,183,136),new Vector3(12,197,126),new Vector3(61,203,107),
                new Vector3(83,194,98),new Vector3(94,177,91),new Vector3(111,114,84),
                new Vector3(123,81,79),new Vector3(134,68,74)};
            mesh.Patch(96,92,coat,(u,v)=>{
                float a = (u-.5f)*Tau, y = Lerp(-350,134,v);
                Vector2 r = Profile(chest,y);
                return new Vector3(broad*r.x*Round(Sin(a),.87f),y,-r.y*Round(Cos(a),.87f));
            },Tau,true);
            // Knit mock neck with a turned edge. A solid annulus covers the clipped shoulder boundary.
            var neck = new Vector3[]{new Vector3(94,95,97),new Vector3(115,89,93),
                new Vector3(138,81,86),new Vector3(157,78,85),new Vector3(163,76,82)};
            mesh.Patch(80,30,shirt,(u,v)=>{
                float a = (u-.5f)*Tau,y = Lerp(94,163,v);
                var r = Profile(neck,y);
                return new Vector3(r.x*Sin(a),y,-r.y*Cos(a));
            },Tau,true);
            mesh.Patch(80,5,shirt,(u,v)=>new Vector3((76-43*v)*Sin(Tau*u),163-6*v,-(82-44*v)*Cos(Tau*u)),Tau,true);
            mesh.Patch(80,5,shirt*.86f,(u,v)=>new Vector3(79*Sin(Tau*u),155+3*v,-86*Cos(Tau*u)),Tau,true);
            Vector3 Front(float x,float y,float depth)
            {
                var r = Profile(chest,y);
                float z = r.y*Pow(Max(0,1-Pow(Abs(x)/(r.x*broad),2/.87f)),.435f);
                if(y>94) z = Max(z,Profile(neck,y).y*Sqrt(Max(0,1-Pow(x/Profile(neck,y).x,2))));
                return new Vector3(x,y,-z-depth);
            }
            float Opening(float y) => Lerp(0,77,InverseLerp(-146,127,y));
            mesh.Patch(48,64,shirt,(u,v)=>{
                float y = Lerp(-146,122,v);
                return Front((u*2-1)*Opening(y),y,3);
            },2);
            for(int side=-1;side<=1;side+=2)
            {
                var sleeve = new Vector3[]{ new Vector3(-352,56,71),new Vector3(-205,56,70),
                    new Vector3(-115,64,78),new Vector3(0,71,87),new Vector3(48,67,83),
                    new Vector3(71,58,72),new Vector3(86,40,54),new Vector3(93,23,31),new Vector3(95,1,1)};
                mesh.Patch(48,80,coat*.92f,(u,v)=>{
                    float y = Lerp(-352,95,v), a = Tau*u;
                    Vector2 r = Profile(sleeve,y);
                    float center = Lerp(224,165,v*v)*broad;
                    float crease = Sin(.13f*y+3*Cos(a))*2*InverseLerp(-90,-242,y);
                    return new Vector3(side*center+(r.x+crease)*Sin(a),y,4-(r.y+crease)*Cos(a));
                },Tau,true);
                // Lower lapel and notched collar, tapering to the single front fastening.
                Vector3 Fold(float u,float v)
                {
                    float top = 52-14*u;
                    float y = Lerp(-156,top,v);
                    float x = Opening(y)-4+u*68*Pow(v,.78f);
                    return Front(side*x,y,7+5*Sin(u*PI));
                }
                mesh.Patch(18,54,fold,Fold);
                mesh.Patch(2,54,coat*.68f,(u,v)=>Fold(.93f+.024f*u,v)+Vector3.back*1.2f);
                mesh.Patch(20,28,fold*1.09f,(u,v)=>{
                    float y = Lerp(45+12*u,128-19*u,v);
                    float x = Opening(y)-4+u*Lerp(65,18,v);
                    return Front(side*x,y,9+7*Sin(PI*u));
                });
            }
            for(int k=0;k<3;k++)
            {
                float y=-157-k*69;
                mesh.Oval(trim,Front(0,y,6),new Vector3(8,8,4));
            }
            mesh.Patch(10,6,fold,(u,v)=>Front(91+54*u,-43+6*v+5*u,3));
            mesh.Oval(trim,Front(86,21,13),new Vector3(8,8,3));
            mesh.Oval(coat,Front(86,21,15),new Vector3(5,5,2));
            return mesh.Finish("Tailored"+id);
        }

        static GameObject Child(Transform parent,string label)
        {
            var existing=parent.Find(label);
            if(existing) return existing.gameObject;
            var g=new GameObject(label);
            g.transform.SetParent(parent,false);
            return g;
        }
        static GameObject Piece(Transform parent,Mesh mesh,Material mat)
        {
            var obj=Child(parent,mesh.name);
            if(!obj.TryGetComponent<MeshFilter>(out var filter)) filter=obj.AddComponent<MeshFilter>();
            if(!obj.TryGetComponent<MeshRenderer>(out var renderer)) renderer=obj.AddComponent<MeshRenderer>();
            filter.sharedMesh=mesh;
            renderer.sharedMaterial=mat;
            obj.SetActive(false);
            return obj;
        }

        [MenuItem("GNM/Build presenter")]
        public static void Generate()
        {
            var scene=SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.path!=PortraitBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open and save Portrait in edit mode first.");
            var roots=scene.GetRootGameObjects();
            var studio=roots.Single(g=>g.name=="Portrait Studio").GetComponent<PortraitStudio>();
            if(!studio.TryGetComponent<PresenterLook>(out var look)) look=studio.gameObject.AddComponent<PresenterLook>();
            look.lens=roots.Single(g=>g.name=="Portrait Camera").GetComponent<Camera>();
            look.background=studio.backdrop;
            look.head=studio.face;
            look.original=studio.face.sharedMaterial;
            look.classicParts=new[]{"Shoulders","Collar","Lapels","Piping"}.Select(n=>roots.Single(g=>g.name==n)).ToArray();
            look.skin=PortraitBuilder.Mat("Skin","GNM/Presenter Skin","ffffff");
            var cloth=PortraitBuilder.Mat("Weave","GNM/Presenter Fabric","ffffff");
            var hair=PortraitBuilder.Mat("Strands","GNM/Presenter Fabric","ffffff");
            hair.SetFloat("_Hair",1);
            EditorUtility.SetDirty(hair);
            look.torso=Child(studio.transform,"Presenter wardrobe").transform;
            look.hair=new GameObject[3];
            look.garments=new GameObject[3];
            for(int id=0;id<3;id++)
            {
                look.hair[id]=Piece(studio.face.transform,Hair(id),hair);
                look.garments[id]=Piece(look.torso,Outfit(id),cloth);
            }
            EditorUtility.SetDirty(look);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Portrait save failed.");
            AssetDatabase.SaveAssets();
        }
    }
}
