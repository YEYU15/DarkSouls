using System.Collections.Generic;
using UnityEngine;

/// <summary>根据一次拳脚触地采样生成局部地表动画，只绘制石板、裂缝和尘浪。</summary>
public sealed class GolemGroundFracture : MonoBehaviour
{
    /// <summary>所有落点共用的地表动画材质。</summary>
    private static Material material;
    /// <summary>尘浪使用独立的透明绘制顺序，让半透明云团可以重叠。</summary>
    private static Material dustMaterial;
    /// <summary>本次冲击的静态网格，运动由着色器按顶点参数计算。</summary>
    private Mesh mesh;
    /// <summary>绘制本次冲击的组件。</summary>
    private MeshRenderer surface;
    /// <summary>这个落点的地面贴图与独立计时。</summary>
    private MaterialPropertyBlock properties;
    /// <summary>相对于触地点的网格顶点。</summary>
    private readonly List<Vector3> positions = new();
    /// <summary>断面和板面的局部法线。</summary>
    private readonly List<Vector3> normals = new();
    /// <summary>板面使用原铺地纹理坐标，尘浪使用自己的局部坐标。</summary>
    private readonly List<Vector2> uv = new();
    /// <summary>顶点所属表面、传播延迟、最大抬高和倾斜产生的高度差。</summary>
    private readonly List<Vector4> animation = new();
    /// <summary>每个顶点的水平移动向量、纹理变化种子和翘起角度。</summary>
    private readonly List<Vector4> motion = new();
    /// <summary>前表面三角形索引。</summary>
    private readonly List<int> indices = new();
    /// <summary>落点在原地面材质中的纹理坐标。</summary>
    private Vector2 groundUV;
    /// <summary>局部横向每米对应的地面纹理变化。</summary>
    private Vector2 uvX;
    /// <summary>局部前向每米对应的地面纹理变化。</summary>
    private Vector2 uvZ;
    /// <summary>落点的局部随机序列，不改变游戏的随机数状态。</summary>
    private System.Random random;
    /// <summary>触地的游戏时间。</summary>
    private float started;
    /// <summary>按触地类型制作前进的断层或从落拳点分叉的裂纹，使用同一个地面采样校准纹理。</summary>
    public void Play(float radius, bool foot, RaycastHit ground, bool doubleFist)
    {
        if (!material)
            material = Resources.Load<Material>("GolemImpact");
        surface = gameObject.AddComponent<MeshRenderer>();
        if (!dustMaterial)
        {
            dustMaterial = new Material(material)
            {
                name = "石像贴地尘浪",
                renderQueue = 3001
            };
            dustMaterial.SetFloat("_DepthWrite", 0f);
        }

        surface.sharedMaterials = new[]
        {
            material,
            dustMaterial
        };
        surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mesh = new Mesh
        {
            name = "石像触地断层"
        };
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        random = new System.Random(Mathf.RoundToInt(ground.point.x * 131f) ^ Mathf.RoundToInt(ground.point.z * 271f));
        properties = new MaterialPropertyBlock();
        ReadGround(ground);
        float visualRadius = radius * (doubleFist ? 1.42f : 1.18f);
        properties.SetFloat("_CraterRadius", doubleFist ? visualRadius : 0f);
        if (foot)
            MakeSteps(visualRadius);
        else
        {
            if (doubleFist) MakeCrater(visualRadius);
            MakeFissures(visualRadius, doubleFist);
            if (doubleFist) EjectRubble(visualRadius);
        }
        int solidCount = indices.Count;
        MakeDust(visualRadius * (doubleFist ? 1.24f : 1f), foot, doubleFist);
        mesh.SetVertices(positions);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv);
        mesh.SetUVs(1, animation);
        mesh.SetUVs(2, motion);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(indices, 0, solidCount, 0);
        mesh.SetTriangles(indices, solidCount, indices.Count - solidCount, 1);
        var bounds = mesh.bounds;
        bounds.Expand(new Vector3(4f, 2f, 4f));
        mesh.bounds = bounds;
        started = Time.time;
        Update();
    }

    /// <summary>按地面网格的纹理坐标采样两个切向偏移，让板面翘起前与脚下铺地接续。</summary>
    private void ReadGround(RaycastHit hit)
    {
        var renderer = hit.collider.GetComponent<Renderer>();
        var source = renderer ? renderer.sharedMaterial : null;
        bool textured = hit.collider is MeshCollider && source && source.mainTexture;
        properties.SetFloat("_UsePavement", textured ? 1f : 0f);
        if (!textured)
            return;
        var scale = source.mainTextureScale;
        groundUV = Vector2.Scale(hit.textureCoord, scale) + source.mainTextureOffset;
        uvX = Vector2.Scale(UvStep(hit, transform.right), scale);
        uvZ = Vector2.Scale(UvStep(hit, transform.forward), scale);
        properties.SetTexture("_Pavement", source.mainTexture);
    }

    /// <summary>沿同一碰撞面测出一米位移的纹理坐标变化。</summary>
    private static Vector2 UvStep(RaycastHit hit, Vector3 direction)
    {
        const float step = .025f;
        var ray = new Ray(hit.point + direction * step + hit.normal * .15f, -hit.normal);
        return hit.collider.Raycast(ray, out var next, .3f) ? (next.textureCoord - hit.textureCoord) / step : Vector2.zero;
    }

    /// <summary>返回局部伪随机范围值。</summary>
    private float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());
    /// <summary>先划出四道从脚前向外传播的断层，再沿各自不同的断口将每道分成几块。</summary>
    private void MakeSteps(float radius)
    {
        const int last = 9;
        var edges = new Vector3[5, last + 1];
        float lean = Range(-.33f, .33f);
        for (int edge = 0; edge <= 4; edge++)
        {
            float halfSpan = (.71f + edge * .34f) * Range(.92f, 1.09f);
            float skew = Range(-.29f, .29f);
            for (int i = 0; i <= last; i++)
            {
                float across = 2f * i / last - 1f;
                float x = halfSpan * across + lean * edge * .22f + Range(-.08f, .08f);
                float z = .14f + 1.03f * edge + skew * across + Range(-.22f, .22f);
                edges[edge, i] = radius * new Vector3(x, 0, z);
            }
        }

        for (int row = 0; row < 4; row++)
        {
            int pieces = row == 0 ? 2 : random.Next(2, 4);
            int nearStart = 0;
            int farStart = 0;
            for (int piece = 0; piece < pieces; piece++)
            {
                int remaining = pieces - piece - 1;
                int nearEnd = remaining == 0 ? last : random.Next(nearStart + 2, last - 2 * remaining + 1);
                int farEnd = remaining == 0 ? last : Mathf.Clamp(nearEnd + random.Next(-1, 2), farStart + 2, last - 2 * remaining);
                var rim = new List<Vector3>();
                for (int i = nearStart; i <= nearEnd; i++) rim.Add(edges[row, i]);
                for (int i = farEnd; i >= farStart; i--) rim.Add(edges[row + 1, i]);

                // 在部分断面削掉一角。相邻板仍能沿同一道断层拼回原来的铺地。
                int corner = random.Next(2) == 0 ? nearEnd - nearStart : rim.Count - 1;
                Vector3 tip = rim[corner];
                Vector3 outgoing = rim[(corner + 1) % rim.Count];
                rim[corner] = Vector3.Lerp(tip, rim[corner - 1], Range(.09f, .54f));
                rim.Insert(corner + 1, Vector3.Lerp(tip, outgoing, Range(.13f, .56f)));
                float delay = .013f + row * .088f + Range(0f, .054f);
                RaiseSlab(rim, radius, delay);
                nearStart = nearEnd;
                farStart = farEnd;
            }
        }
    }

    /// <summary>按每块断石自己的支撑边倾起顶面，让一侧留在地里，另一侧露出断面。</summary>
    private void RaiseSlab(List<Vector3> rim, float radius, float delay)
    {
        var center = Vector3.zero;
        foreach (var point in rim) center += point;
        center /= rim.Count;
        var direction = Quaternion.Euler(0, Range(-100f, 100f), 0) * Vector3.forward;
        float tilt = Range(.21f, .89f);
        float farEdge = float.NegativeInfinity;
        float hinge = float.PositiveInfinity;
        for (int i = 0; i < rim.Count; i++)
        {
            rim[i] = Vector3.Lerp(rim[i], center, .045f);
            float arm = Vector3.Dot(rim[i] - center, direction);
            hinge = Mathf.Min(hinge, arm);
            farEdge = Mathf.Max(farEdge, arm);
        }

        tilt = Mathf.Min(tilt, radius * Range(.49f, .84f) / (farEdge - hinge));
        float seed = Range(1, 100);
        float lift = radius * Range(.025f, .16f);
        float thickness = radius * Range(.28f, .52f);
        int Point(Vector3 p, Vector3 normal, float kind)
        {
            bool buried = p.y < -.025f;
            float lever = Vector3.Dot(p - center, direction) - hinge;
            var timing = new Vector4(kind, delay, buried ? 0f : lift, buried ? 0f : lever * tilt);
            var drift = buried ? Vector3.zero : direction * .026f;
            return Vertex(p, normal, groundUV + uvX * p.x + uvZ * p.z, timing, new Vector4(drift.x, drift.z, seed, tilt));
        }

        for (int i = 0; i < rim.Count; i++)
        {
            var a = rim[i];
            var b = rim[(i + 1) % rim.Count];
            var innerA = Vector3.Lerp(a, center, .045f);
            var innerB = Vector3.Lerp(b, center, .045f);
            var lipA = a - Vector3.up * .009f;
            var lipB = b - Vector3.up * .009f;
            var normal = Vector3.Cross(Vector3.up, b - a).normalized;
            Triangle(Point(center, Vector3.up, 0), Point(innerA, Vector3.up, 0), Point(innerB, Vector3.up, 0));
            // 翻起的板边会露出粗糙的暗色石底，回落后原砖面重新盖住它。
            int Bed(Vector3 p) => Vertex(p, Vector3.up, groundUV + uvX * p.x + uvZ * p.z,
                new Vector4(3, delay, 0, 0), new Vector4(0, 0, seed, 0));
            Triangle(Bed(center), Bed(a), Bed(b));
            var bevel = (normal + Vector3.up).normalized;
            Quad(Point(innerA, bevel, 1), Point(innerB, bevel, 1), Point(lipB, bevel, 1), Point(lipA, bevel, 1));
            Quad(Point(lipA, normal, 1), Point(lipB, normal, 1), Point(b - Vector3.up * thickness, normal, 1), Point(a - Vector3.up * thickness, normal, 1));
        }
    }

    /// <summary>在拳下围出不规则的坑底和坑壁。内层先塌，外圈仍接在原铺地的高度。</summary>
    private void MakeCrater(float radius)
    {
        int count = random.Next(8, 12);
        var inner = new Vector3[count];
        var rim = new Vector3[count];
        float yaw = Range(0, 360);
        for (int i = 0; i < count; i++)
        {
            var direction = Quaternion.Euler(0, yaw + (i + Range(-.17f, .17f)) * 360f / count, 0) * Vector3.forward;
            inner[i] = direction * (radius * Range(.34f, .55f));
            rim[i] = direction * (radius * Range(.88f, 1.15f));
        }
        float depth = radius * .48f;
        int Point(Vector3 p, float drop, Vector3 normal) => Vertex(p, normal,
            groundUV + uvX * p.x + uvZ * p.z,
            new Vector4(5, 0, -drop, drop / depth), Vector4.zero);
        for (int i = 0; i < count; i++)
        {
            int next = (i + 1) % count;
            Triangle(Point(Vector3.zero, depth, Vector3.up), Point(inner[i], depth * .77f, Vector3.up),
                Point(inner[next], depth * .77f, Vector3.up));
            var facing = (Vector3.up - (rim[i] + rim[next]).normalized * .8f).normalized;
            Quad(Point(inner[i], depth * .77f, facing), Point(rim[i], 0, facing),
                Point(rim[next], 0, facing), Point(inner[next], depth * .77f, facing));
        }
        SinkPavement(rim, radius, depth);
    }

    /// <summary>用六块能拼回同一片铺地的断板覆盖坑底。分别绕断口内倾，缝隙露出下面的碎石。</summary>
    private void SinkPavement(Vector3[] rim, float radius, float depth)
    {
        var seeds = new Vector3[6];
        seeds[0] = new Vector3(Range(-.16f,.16f), 0, Range(-.16f,.16f)) * radius;
        float yaw = Range(0, 360);
        for (int i = 1; i < seeds.Length; i++)
            seeds[i] = Quaternion.Euler(0,yaw+(i+Range(-.32f,.32f))*72f,0) * Vector3.forward * (radius*Range(.46f,.84f));

        for (int i=0; i<seeds.Length; i++)
        {
            var cell = new List<Vector3>(rim);
            for (int j=0; j<seeds.Length; j++)
            {
                if (i==j) continue;
                var axis = seeds[j]-seeds[i];
                var middle = (seeds[i]+seeds[j])*.5f;
                var clipped = new List<Vector3>();
                var a=cell[cell.Count-1];
                float da=Vector3.Dot(a-middle,axis);
                foreach(var b in cell)
                {
                    float db=Vector3.Dot(b-middle,axis);
                    if ((da<0)!=(db<0)) clipped.Add(Vector3.Lerp(a,b,da/(da-db)));
                    if (db<=0) clipped.Add(b);
                    a=b; da=db;
                }
                cell=clipped;
            }
            var center=Vector3.zero;
            foreach(var p in cell) center+=p;
            center/=cell.Count;
            float level=Range(.58f,.81f);
            float seed=Range(0,100);
            float Drop(Vector3 p) => depth * Mathf.Clamp01(1-p.magnitude/(radius*1.08f)) * level;
            int Point(Vector3 p,Vector3 n) => Vertex(p,n,groundUV+uvX*p.x+uvZ*p.z,
                new Vector4(9,0,-Drop(p),Drop(p)/depth),new Vector4(0,0,seed,0));
            for(int k=0;k<cell.Count;k++)
            {
                var a=Vector3.Lerp(cell[k],center,.12f);
                var b=Vector3.Lerp(cell[(k+1)%cell.Count],center,.12f);
                var n=Vector3.Cross(a-center-Vector3.up*(Drop(a)-Drop(center)),b-center-Vector3.up*(Drop(b)-Drop(center))).normalized;
                if(n.y<0)n=-n;
                Triangle(Point(center,n),Point(a,n),Point(b,n));
            }
        }
    }


    /// <summary>沿同一条主缝把两侧铺石推往相反方向。越靠外，错开量、板边高度和断面宽度越小。</summary>
    private void BreakBanks(Vector3[] path, float radius)
    {
        for (int sign = -1; sign <= 1; sign += 2)
        {
            int start = sign < 0 ? 2 : 3;
            while (start < path.Length - 3)
            {
                int end = Mathf.Min(start + random.Next(2, 5), path.Length - 2);
                var a = path[start];
                var b = path[end];
                var along = (b - a).normalized;
                var side = Vector3.Cross(Vector3.up, along) * sign;
                float strength = 1f - start / (float)(path.Length - 1);
                float width = radius * strength * Range(.55f, 1.16f);
                var corners = new[] { a, path[(start + end) / 2], b,
                    b + side * width * Range(.36f, .79f), Vector3.Lerp(a, b, Range(.24f,.66f)) + side * width,
                    a + side * width * Range(.47f,.83f) };
                float delay = .058f + .165f * start / (path.Length - 1);
                float lift = radius * strength * Range(.23f,.56f);
                ShiftPlate(corners, side, radius * strength * Range(.09f, .23f), lift, width, delay);
                start = end;
            }
        }
    }

    /// <summary>保留石板原来的砖纹，抬起靠缝的一边，露出的断面接回地表。</summary>
    private void ShiftPlate(Vector3[] corners, Vector3 side, float spread, float lift, float width, float delay)
    {
        var center = Vector3.zero;
        foreach (var p in corners) center += p;
        center /= corners.Length;
        float seed = Range(1, 100);
        int Point(Vector3 p, Vector3 normal, bool wall, bool baseEdge)
        {
            float bank = Mathf.Clamp01(1 - Vector3.Dot(p - corners[0], side) / width);
            var drift = baseEdge ? Vector3.zero : side * spread;
            var timing = new Vector4(wall ? 7 : 6, delay, baseEdge ? 0 : lift * (.09f + .91f * bank), 0);
            return Vertex(p, normal, groundUV + uvX * p.x + uvZ * p.z, timing, new Vector4(drift.x, drift.z, seed, 0));
        }
        var topNormal = (Vector3.up + side * (lift / width)).normalized;
        for (int i = 0; i < corners.Length; i++)
        {
            var a = Vector3.Lerp(corners[i], center, .035f);
            var b = Vector3.Lerp(corners[(i+1) % corners.Length], center, .035f);
            var normal = Vector3.Cross(b - a, Vector3.up).normalized;
            if (Vector3.Dot(normal, a - center) < 0) normal = -normal;
            Triangle(Point(center, topNormal, false, false), Point(a, topNormal, false, false), Point(b, topNormal, false, false));
            Quad(Point(a, normal, true, false), Point(b, normal, true, false),
                Point(b - Vector3.up * .018f, normal, true, true), Point(a - Vector3.up * .018f, normal, true, true));
        }
    }


    /// <summary>沿拳印的主破裂方向生成两条长缝和较短的侧缝。细支缝从主缝的实际拐点开始。</summary>
    private void MakeFissures(float radius, bool doubleFist)
    {
        float axis = Range(0, 360);
        int count = random.Next(3, 5);
        for (int i = 0; i < count; i++)
        {
            float angle = axis + (i % 2) * 180f + (i / 2) * 89f + Range(-28f, 28f);
            var direction = Quaternion.Euler(0, angle, 0) * Vector3.forward;
            float length = radius * (i < 2 ? Range(3.25f, 4.3f) : Range(1.25f, 2.7f));
            var path = CrackPath(Vector3.zero, direction, length, i < 2 ? 12 : 8);
            float width = radius * Range(.090f, .139f);
            Crack(path, width, 0f, radius);
            if (doubleFist && i < 2) BreakBanks(path, radius);
            if (i >= 2) continue;
            int fork = random.Next(3, path.Length - 4);
            var tangent = (path[fork + 1] - path[fork - 1]).normalized;
            float turn = Range(27f, 61f) * (random.Next(2) == 0 ? -1 : 1);
            var branch = CrackPath(path[fork], Quaternion.Euler(0, turn, 0) * tangent, length * Range(.24f, .48f), 7);
            float distance = 0;
            for (int j = 1; j <= fork; j++) distance += Vector3.Distance(path[j - 1], path[j]);
            Crack(branch, width * .45f, distance * .044f / radius, radius);
        }
    }

    /// <summary>改变相邻两段的长短和走向，让裂缝绕出不等长的折线并保留总体延伸方向。</summary>
    private Vector3[] CrackPath(Vector3 start, Vector3 direction, float length, int steps)
    {
        var path = new Vector3[steps + 1];
        path[0] = start;
        float bend = Range(-20f, 20f);
        for (int i = 1; i <= steps; i++)
        {
            if ((i & 1) == 1)
                bend = Range(-44f, 44f);
            var course = Quaternion.Euler(0, bend + Range(-6f, 6f), 0) * direction;
            path[i] = path[i - 1] + course * (length / steps * Range(.60f, 1.38f));
        }
        return path;
    }

    /// <summary>沿折线连接连续横截面。缝底贴地，错起的两侧断唇按各自法线受光，末端收成细线。</summary>
    private void Crack(Vector3[] path, float width, float delay, float radius)
    {
        float travel = 0;
        int previous = 0;
        float seed = Range(1, 100);
        for (int i = 0; i < path.Length; i++)
        {
            if (i > 0) travel += Vector3.Distance(path[i - 1], path[i]);
            float progress = i / (float)(path.Length - 1);
            var tangent = path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)];
            var across = Vector3.Cross(Vector3.up, tangent).normalized;
            float halfWidth = width * Mathf.Lerp(1f, .025f, progress) * Range(.53f, 1.34f);
            float leftLip = halfWidth * Range(.03f, .21f);
            float rightLip = halfWidth * Range(.10f, .47f);
            int index = positions.Count;
            void Point(float x, float height, Vector3 normal)
            {
                var p = path[i] + across * (x * halfWidth);
                var pavement = groundUV + uvX * p.x + uvZ * p.z;
                Vertex(p, normal, new Vector2(x, progress),
                    new Vector4(2f, delay + travel * .044f / radius, height, 0),
                    new Vector4(pavement.x, pavement.y, seed, 0));
            }
            Point(-1.48f, -.010f, Vector3.up);
            Point(-.68f, leftLip, (Vector3.up + across * .52f).normalized);
            Point(-.08f, -.009f, (Vector3.up + across).normalized);
            Point(.62f, rightLip, (Vector3.up - across * .85f).normalized);
            // 右侧折起的原铺面沿缝间断翘起，较宽的一侧能显出砖面和断壁的高度差。
            float shoulder = 1.65f + 1.35f * Mathf.PerlinNoise(seed, progress * 8f);
            Point(shoulder, -.010f, Vector3.up);
            if (i > 0)
                for (int band = 0; band < 4; band++)
                    Quad(previous + band, previous + band + 1, index + band + 1, index + band);
            previous = index;
        }
    }

    /// <summary>第一批碎石从拳边弹出，较远的碎石等待地面冲击抵达后再起跳。</summary>
    private void EjectRubble(float radius)
    {
        for (int rock = 0; rock < 17; rock++)
        {
            var dir = Quaternion.Euler(0, Range(0,360), 0) * Vector3.forward;
            var side = Vector3.Cross(Vector3.up, dir);
            float distance = Range(.48f, 2.75f);
            var center = dir * (distance * radius);
            float size = radius * (rock % 6 == 0 ? Range(.19f,.25f) : Range(.05f,.14f));
            float lift = radius * Range(.46f, 1.32f) / Mathf.Sqrt(distance + .4f);
            var drift = dir * (radius * Range(.32f, 1.45f));
            // 离拳较远的较大碎块等外圈再次翻起才抛出，让第二拍沿缝向外走。
            bool outer = distance > 1.65f && rock % 3 != 0;
            float delay = .072f + .072f * distance + Range(0,.055f) + (outer ? .18f : 0f);
            if (outer) lift *= 1.35f;
            float seed = Range(1,100);
            float duration = Mathf.Sqrt(8f * lift / 9.81f);
            var rim = new Vector3[5];
            for (int i = 0; i < rim.Length; i++)
            {
                float angle = (i + Range(-.18f,.18f)) * Mathf.PI * 2 / rim.Length;
                rim[i] = center + (dir * Mathf.Sin(angle) + side * Mathf.Cos(angle) * .76f) * (size * Range(.72f,1.15f));
            }
            var crown = center + Vector3.up * (size * .46f) + dir * size * .13f;
            var sole = center - Vector3.up * (size * .46f);
            int Point(Vector3 p, Vector3 n) => Vertex(p,n,new Vector2(Vector3.Dot(p-center,dir),p.y),
                new Vector4(8,delay,lift,duration),new Vector4(drift.x,drift.z,seed,0));
            for (int i=0;i<rim.Length;i++)
            {
                var a=rim[i]; var b=rim[(i+1)%rim.Length];
                var topA=Vector3.Lerp(a,crown,.41f)+Vector3.up*(size*.19f);
                var topB=Vector3.Lerp(b,crown,.41f)+Vector3.up*(size*.19f);
                var outward=(a+b-2*center).normalized;
                Quad(Point(a,outward),Point(b,outward),Point(topB,outward),Point(topA,outward));
                var top=Vector3.Cross(topB-crown,topA-crown).normalized;
                var bottom=Vector3.Cross(a-sole,b-sole).normalized;
                if (top.y < 0) top=-top;
                if (bottom.y > 0) bottom=-bottom;
                Triangle(Point(crown,top),Point(topA,top),Point(topB,top));
                Triangle(Point(sole,bottom),Point(b,bottom),Point(a,bottom));
            }
        }
    }


    /// <summary>在裂口外侧排布高低错开的薄尘团，按局部方向贴地向外摊开。</summary>
    private void MakeDust(float r, bool foot, bool doubleFist)
    {
        int count = foot ? 13 : 22;
        float angle = Range(-9f, 9f);
        for (int i = 0; i < count; i++)
        {
            float heading = foot ? Mathf.Lerp(-53f, 53f, i / (float)(count - 1)) : 360f * i / count;
            var dir = Quaternion.Euler(0, angle + heading + Range(-6f, 6f), 0) * Vector3.forward;
            var side = Vector3.Cross(Vector3.up, dir);
            var center = dir * r * Range(.38f, 1.24f) + Vector3.up * Range(.018f, .046f);
            float distance = r * (foot ? Range(2.65f, 4.8f) : Range(2.45f, 3.95f));
            float width = r * Range(.75f, 1.40f);
            float depth = r * Range(.75f, 1.28f);
            float seed = Range(0, 100);
            float delay = doubleFist ? (i % 4 == 0 ? Range(.045f,.09f) : Range(.16f,.29f)) : Range(.035f, .13f);
            bool outer = doubleFist && i % 3 == 1;
            if (outer)
            {
                delay += .17f;
                distance *= 1.24f;
            }
            var move = new Vector4(dir.x * distance, dir.z * distance, seed, 0);
            int Point(float x, float z) => Vertex(center + side * x * width + dir * z * depth + Vector3.up * ((1 - z) * .033f), Vector3.up, new Vector2(x, z), new Vector4(4, delay, .045f, 0), move);
            Quad(Point(-1, -1), Point(1, -1), Point(1, 1), Point(-1, 1));
        }
    }

    /// <summary>追加一个带纹理和运动参数的顶点。</summary>
    private int Vertex(Vector3 p, Vector3 normal, Vector2 tex, Vector4 timing, Vector4 move)
    {
        int i = positions.Count;
        positions.Add(p);
        normals.Add(normal);
        uv.Add(tex);
        animation.Add(timing);
        motion.Add(move);
        return i;
    }

    /// <summary>登记三角形索引。</summary>
    private void Triangle(int a, int b, int c)
    {
        indices.Add(a);
        indices.Add(b);
        indices.Add(c);
    }

    /// <summary>登记一个连续四边形。</summary>
    private void Quad(int a, int b, int c, int d)
    {
        Triangle(a, b, c);
        Triangle(a, c, d);
    }

    /// <summary>更新时间，让石板回落、尘浪消退，最后移除残余地缝。</summary>
    private void Update()
    {
        float age = Time.time - started;
        if (age > 1.34f)
        {
            Destroy(gameObject);
            return;
        }

        properties.SetFloat("_ImpactAge", age);
        surface.SetPropertyBlock(properties);
    }

    /// <summary>销毁这个落点自己的网格。</summary>
    private void OnDestroy()
    {
        if (mesh)
            Destroy(mesh);
    }
}
