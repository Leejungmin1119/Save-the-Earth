using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class CombatEffects
{
    [System.Serializable]
    public class Settings
    {
        [Range(0, 1)] public float volume = .8f;
        [Range(0, 1)] public float draw = .17f;
        [Range(0, 1)] public float slash = .54f;
        [Range(0, 1)] public float strike = .55f;
        [Range(0, 1)] public float fracture = .73f;
        [Range(0, 1)] public float collapse = .42f;
        [Range(0, 1)] public float flyby = .82f;
        [Range(0, 2)] public float brightness = 1;
    }

    enum Cue { Draw, Slash, Strike, Fracture, Collapse, Flyby }
    enum Shape { Glint, Spark, Dust, Streak }
    struct Mote
    {
        public Shape shape;
        public Vector2 start, velocity;
        public Color tint;
        public float born, life, size;
    }

    readonly Settings settings;
    readonly Camera camera;
    readonly GameObject root;
    readonly AudioSource[] sources = new AudioSource[6];
    readonly Mesh mesh;
    readonly Material material;
    readonly List<Mote> motes = new(256);
    readonly List<Vector3> vertices = new(2400);
    readonly List<Color> colors = new(2400);
    readonly List<Vector2> uv = new(2400);
    readonly List<int> triangles = new(4800);
    readonly System.Random random = new();
    float clock, nextStream;
    bool passing, drawing;
    Vector2 last;
    static readonly Color Gold = new(1,.62f,.16f);
    static readonly Color Ice = new(.48f,.91f,1);

    public CombatEffects(Camera camera, Settings settings)
    {
        this.settings = settings;
        this.camera = camera;
        root = new GameObject("Combat Effects");
        root.transform.SetParent(camera.transform,false);
        for (int i=0; i<sources.Length; i++)
        {
            var source = root.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.clip = Resources.Load<AudioClip>("CombatAudio/" + (Cue)i);
            sources[i] = source;
        }

        mesh = new Mesh { name = "Combat sparks" };
        mesh.MarkDynamic();
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = root.AddComponent<MeshRenderer>();
        material = new Material(GraphicsSettings.currentRenderPipeline.defaultParticleMaterial);
        material.renderQueue = 3130;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    float Range(float a, float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
    Vector2 ScreenPoint(Vector2 p) => (p-camera.pixelRect.center)/Mathf.Max(1,camera.pixelHeight);

    void Play(Cue cue, float volume)
    {
        var s = sources[(int)cue];
        if (!s.clip || volume <= 0 || settings.volume <= 0) return;
        if (cue == Cue.Collapse && s.isPlaying && s.time < .55f) return;
        s.pitch = cue == Cue.Flyby ? 1 : Range(.94f,1.06f);
        s.volume = settings.volume*volume;
        s.Play();
    }

    void Emit(Shape shape, Vector2 p, Vector2 v, Color tint, float size, float life)
    {
        if (motes.Count >= 384 || settings.brightness <= 0) return;
        motes.Add(new Mote { shape=shape, start=p, velocity=v, tint=tint,
            size=size, life=life, born=clock });
    }

    public void Begin(Vector2 point)
    {
        last = ScreenPoint(point);
        drawing = false;
    }

    public void Trace(Vector2 point)
    {
        Vector2 end = ScreenPoint(point);
        float distance = (end-last).magnitude;
        if (distance < .012f) return;
        if (!drawing) Play(Cue.Draw, settings.draw);
        drawing = true;
        int count = Mathf.Clamp((int)(distance/.032f),1,10);
        for (int i=0; i<count; i++)
        {
            Vector2 p = Vector2.Lerp(last,end,Range(0,1));
            Emit(Shape.Glint,p,new Vector2(Range(-.10f,.10f),Range(-.50f,.14f)),
                Range(0,1)<.75f ? Ice : Gold, Range(.007f,.018f),Range(.24f,.48f));
        }
        last = end;
    }

    public void Release(Vector2 point)
    {
        sources[(int)Cue.Draw].volume *= .4f;
        Play(Cue.Slash,settings.slash);
        Emit(Shape.Glint,ScreenPoint(point),Vector2.zero,Gold,.056f,.145f);
    }

    public void Impact(Vector3 world, bool broken, bool building)
    {
        Vector3 screen = camera.WorldToScreenPoint(world);
        if (screen.z <= 0) return;
        Vector2 p = ScreenPoint(screen);
        float size = building ? .58f : broken ? 1.35f : .88f;
        Emit(Shape.Glint,p,Vector2.zero,Gold,.085f*size,.17f);
        int count = building ? 9 : broken ? 25 : 13;
        for (int i=0; i<count; i++)
        {
            float a = Range(0,Mathf.PI*2);
            var v = new Vector2(Mathf.Cos(a),Mathf.Sin(a))*Range(.22f,1.12f)*size;
            Emit(Shape.Spark,p,v,i%4==0 ? Ice : Gold,Range(.007f,.034f)*size,Range(.12f,.36f));
            if (building && i%2==0)
                Emit(Shape.Dust,p,v*.32f,new Color(.56f,.48f,.44f,.48f),Range(.022f,.055f),Range(.32f,.66f));
        }
    }

    // One audio event per material per stroke, independent of the number of intersections.
    public void FinishStroke(bool strike, bool broken, bool building)
    {
        if (broken) Play(Cue.Fracture,settings.fracture);
        else if (strike) Play(Cue.Strike,settings.strike);
        if (building) Play(Cue.Collapse,settings.collapse*(strike ? .65f : 1));
    }

    public void Advance(float dt, LargeMeteor meteor)
    {
        clock += dt;
        if (meteor == null || !meteor.Split) { passing=false; return; }
        if (!passing && meteor.SecondsToPass <= .52f)
        {
            Play(Cue.Flyby,settings.flyby);
            passing = true;
        }
        float intensity = meteor.PassIntensity;
        if (intensity <= .02f || clock < nextStream) return;
        nextStream = clock + .025f;
        for (int side=-1; side<=1; side+=2)
        {
            var p = new Vector2(side*Range(.14f,.40f)*camera.aspect,Range(-.4f,.4f));
            Emit(Shape.Streak,p,p.normalized*Range(.7f,1.6f),Gold,.15f*intensity,.21f);
        }
    }

    void Vertex(Vector2 p, Color c)
    {
        vertices.Add(p);
        colors.Add(c);
        uv.Add(new Vector2(.5f,.5f));
    }

    void Flare(Vector2 p, Vector2 axis, float width, Color color, bool soft)
    {
        int start=vertices.Count;
        Vector2 v=Vector2.Perpendicular(axis)*width;
        Color edge = color;
        edge.a = 0;
        Vertex(p,soft ? color : Color.Lerp(color,new Color(1,1,1,color.a),.76f));
        Vertex(p+axis,edge);
        Vertex(p+v,edge);
        Vertex(p-axis,edge);
        Vertex(p-v,edge);
        for(int i=0;i<4;i++)
        {
            triangles.Add(start);
            triangles.Add(start+1+(i+1)%4);
            triangles.Add(start+1+i);
        }
    }

    public void Render()
    {
        if (motes.Count==0 && mesh.vertexCount==0) return;
        float depth = camera.nearClipPlane+.04f;
        root.transform.localPosition = Vector3.forward*depth;
        root.transform.localScale = Vector3.one*(2*depth*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f));
        vertices.Clear(); colors.Clear(); uv.Clear(); triangles.Clear();
        for(int i=motes.Count-1;i>=0;i--)
        {
            var m=motes[i];
            float age=clock-m.born;
            float t=age/m.life;
            if(t>=1){motes.RemoveAt(i);continue;}
            var p=m.start+m.velocity*age;
            Color color=m.tint;
            color.a *= (1-t)*settings.brightness;
            float size=m.size*(1-t*.55f);
            if(m.shape==Shape.Glint)
            {
                float width=m.size<.02f ? .24f : .085f;
                Flare(p,Vector2.right*size,width,color,false);
                Flare(p,Vector2.up*size*.78f,width*1.3f,color,false);
                color.a*=.54f;
                Flare(p,Vector2.right*size*.6f,1,color,true);
            }
            else if(m.shape==Shape.Dust)
                Flare(p+Vector2.down*age*age*.28f,Vector2.right*m.size*(.25f+t),.87f,color,true);
            else
            {
                if(m.shape==Shape.Spark) p.y-=.32f*age*age;
                Flare(p,m.velocity.normalized*size,m.shape==Shape.Streak?.022f:.14f,color,false);
            }
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(triangles,0);
        
    }

    public void Dispose()
    {
        if (root) Object.Destroy(root);
        Object.Destroy(mesh);
        Object.Destroy(material);
    }
}
