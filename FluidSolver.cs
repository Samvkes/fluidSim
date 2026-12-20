global using V2 = System.Numerics.Vector2;
global using V3 = System.Numerics.Vector3;
global using V4 = System.Numerics.Vector4;
global using GV2 = Godot.Vector2;
global using Godot;

using System;
using System.Numerics;
using System.ComponentModel;
using System.Collections.Generic;

namespace FluidTest;

public struct Point(int x, int y)
{
    public int X = x;
    public int Y = y;

    public static Point RandomPoint(int size)
    {
        return new ((int)GD.RandRange(0, size - 1), (int)GD.RandRange(0, size - 1));
    }

    public float Dist(int X1, int Y1)
    {
        int x = X1 - X;
        int y = Y1 - Y;
        return MathF.Sqrt(x * x + y * y);
    }

    public Point Div(int val)
    {
        return new Point(X / val, Y / val);
    }
}

public class FluidSolver
{
    float Viscosity = 0.00001f;
    float Diffusion = 0.00001f;
    int CurlStrength = 30;

    float VelocityDamping = 0.8f;
    float DensityDamping = 0.6f;

    const int DiffuseSteps = 0;
    const int ProjectSteps = 10;

    const int DefaultResolution = 330;
    const int DefaultGridRatio = 3;

    const float DefaultDensityAmount = 40;
    const float defaultVelocityMultiplyer = 20;
    const float DefaultBrushSize = 80;

    Point SourcePos = new Point(0,0);

    public readonly int N;
    public readonly int Stride;
    public readonly int GridRatio;

    public readonly int NBig;
    public readonly int StrideBig;

    public V4[] Dye;
    public V4[] DyePrev;

    public V2[] Velocity;
    public V2[] VelocityPrev;

    public float[] Divergence;
    public float[] Pressure;
    public float[] Curl;

    public V4[] DyeSource;
    public V2[] VelocitySource;
    public bool PenDown = false;

    public FluidSolver(int resolution = DefaultResolution, int gridRatio = DefaultGridRatio)
    {

        N = resolution;
        GridRatio = gridRatio;
        NBig = N * GridRatio;

        Stride = N + 2;
        StrideBig = NBig + 2;

        int size = Stride * Stride;
        int sizeBig = StrideBig * StrideBig;

        Dye = new V4[sizeBig];
        DyePrev = new V4[sizeBig];

        Velocity = new V2[size];
        VelocityPrev = new V2[size];

        Divergence = new float[size];
        Pressure = new float[size];
        Curl = new float[size];

        DyeSource = new V4[sizeBig]; 
        Array.Clear(DyeSource); 

        VelocitySource = new V2[size];
        Array.Clear(VelocitySource);
    }

    public int IXV(int x, int y)
        => x + y * Stride;

    public int IXD(int x, int y)
        => x + y * StrideBig;

    V2 BilinearAccess(V2[] ar, V2 where)
    {
        int x1 = (int)MathF.Floor(where.X);
        int x2 = x1 + 1;
        float a1 = where.X - x1;

        int y1 = (int)MathF.Floor(where.Y);
        int y2 = y1 + 1;
        float a2 = where.Y - y1;

        V2 f1 = (1f - a1) * ar[IXV(x1, y1)]
                + a1 * ar[IXV(x2, y1)];

        V2 f2 = (1f - a1) * ar[IXV(x1, y2)]
                + a1 * ar[IXV(x2, y2)];

        return (1f - a2) * f1 + a2 * f2;
    }

    public HashSet<Point> InBetweens(Point p1, Point p2)
    {
        HashSet<Point> betweens = [];
        float slope = (p2.Y - (float)p1.Y) / (p2.X - (float)p1.X);
        int xdif = Math.Abs(p1.X - p2.X);
        int ydif = Math.Abs(p1.Y - p2.Y);
        if (xdif >= ydif)
        {
            int s = Math.Sign(p2.X - p1.X);
            for (int i = 0; i < xdif; i++)
            {
                int bx = p1.X + i * s;
                int by = (int)(((slope * bx) + p1.Y) - slope * p1.X);
                betweens.Add(new Point(bx, by));
            }
        }
        else
        {
            int s = Math.Sign(p2.Y - p1.Y);
            for (int i = 0; i < ydif; i++)
            {
                int by = p1.Y + i * s;
                int bx = (int)(((by - p1.Y) / slope) + p1.X);
                betweens.Add(new Point(bx, by));
            }
        }
        return betweens;
    }

    public void Solve(float delta)
    {
        ClearPreviousAndAddSources(delta);
        VelocityStep(delta);
        DensityStep(delta);
    }

    public void InsertSource(Point p, V3 dye, V2 velocityIn, float velocityMultiplyer = defaultVelocityMultiplyer, float densityAmount = DefaultDensityAmount, float size = DefaultBrushSize)
    {
        float sizeSmall = size / GridRatio; 
        GD.Print(p.X + " " + p.Y);
        Point LastSourcePos = PenDown ? SourcePos : p;
        SourcePos = p;

        Point LastSourcePosSmall = LastSourcePos.Div(GridRatio);
        Point SourcePosSmall = SourcePos.Div(GridRatio);

        HashSet<Point> betweens = [];
        betweens = InBetweens(LastSourcePos, SourcePos);
        betweens.Add(SourcePos);
        foreach (Point b in betweens)
        {
            int r = (int)MathF.Ceiling(size);
            int xmin = Math.Max(1, b.X - r); int xmax = Math.Min(NBig, b.X + r);
            int ymin = Math.Max(1, b.Y - r); int ymax = Math.Min(NBig, b.Y + r);
            for (int i = xmin; i <= xmax; i++)
            {
                for (int j = ymin; j <= ymax; j++)
                {
                    float d = b.Dist(i, j);
                    if (d <= size)
                    {
                        int k = IXD(i, j);
                        float realDens = MathF.Max(DyeSource[k].W, densityAmount * (1f - d / size));
                        DyeSource[k] = new V4(dye * realDens, realDens);
                    }
                }
            }
        }
        HashSet<Point> betweensSmall = [];
        betweensSmall = InBetweens(LastSourcePosSmall, SourcePosSmall);
        betweensSmall.Add(SourcePosSmall);
        V2 realVIn = velocityIn * velocityMultiplyer;
        foreach (Point b in betweensSmall)
        {
            int r = (int)MathF.Ceiling(sizeSmall);
            int xmin = Math.Max(1, b.X - r); int xmax = Math.Min(N, b.X + r);
            int ymin = Math.Max(1, b.Y - r); int ymax = Math.Min(N, b.Y + r);
            for (int i = xmin; i <= xmax; i++)
            {
                for (int j = ymin; j <= ymax; j++)
                {
                    float d = b.Dist(i, j);
                    if (d <= sizeSmall)
                    {
                        int k = IXV(i,j);
                        V2 v = realVIn * (1f - (d / sizeSmall));
                        VelocitySource[k] = VelocitySource[k].Length() > v.Length() ? VelocitySource[k] : v;
                    }
                }
            }
        }
        PenDown = true;
    }

    public void ClearPreviousAndAddSources(float delta)
    {
        Array.Clear(DyePrev);
        Array.Clear(VelocityPrev);

        AddDyeArrays(DyePrev, DyeSource, 1);
        AddVelocityArrays(VelocityPrev, VelocitySource, 1);

        Array.Clear(DyeSource); 
        Array.Clear(VelocitySource); 
    }

    public void AddVelocityArrays(V2[] ar1, V2[] ar2, float delta)
    {
       int size = Stride * Stride; 
       for (int i = 0; i < size; i++) ar1[i] += ar2[i] * delta;
    }

    public void AddDyeArrays(V4[] ar1, V4[] ar2, float delta)
    {
       int size = StrideBig * StrideBig; 
       for (int i = 0; i < size; i++) ar1[i] += ar2[i] * delta;
    }

    public void VelocityStep(float delta)
    {
        AddVelocityArrays(Velocity, VelocityPrev, delta);

        CalculateCurl(delta);

        DiffuseVelocity(delta);
        Project(VelocityPrev);

        AdvectVelocity(delta);
        Project(Velocity);

        float damping = MathF.Exp(-VelocityDamping * delta);
        for (int i = 0; i < Velocity.Length; i++) Velocity[i] *= damping;
    }

    public void DensityStep(float delta)
    {
        AddDyeArrays(Dye, DyePrev, delta);
        DiffuseDye(delta); // todo

        AdvectDye(delta);

        float damping = MathF.Exp(-DensityDamping * delta);
        for (int i = 0; i < Dye.Length; i++)
        {
            Dye[i] *= damping;
        }
    }

    public void DiffuseVelocity(float delta, float steps = DiffuseSteps)
    {
        Velocity.CopyTo(VelocityPrev, 0);
        SetBoundaryVelocity(Velocity);
        float a = delta * Viscosity * N * N;

        for (int k = 0; k < steps; k++)
        {
            for (int i = 1; i <= N; i++)
            {
                for (int j = 1; j <= N; j++)
                {
                    VelocityPrev[IXV(i, j)] = 
                        (Velocity[IXV(i, j)] + //todo 
                            a * (VelocityPrev[IXV(i-1, j)] + 
                            VelocityPrev[IXV(i+1, j)] +
                            VelocityPrev[IXV(i, j-1)] + 
                            VelocityPrev[IXV(i, j+1)])
                        ) / (1 + 4 * a);
                }
            }
            SetBoundaryVelocity(VelocityPrev);
        }
    }

    public void DiffuseDye(float delta)
    {
        Dye.CopyTo(DyePrev, 0);
        float a = delta * Diffusion * NBig * NBig;

        for (int k = 0; k < DiffuseSteps; k++)
        {
            for (int i = 1; i <= NBig; i++)
            {
                for (int j = 1; j <= NBig; j++)
                {
                    //todo
                    DyePrev[IXD(i, j)] = (Dye[IXD(i, j)] + a * (DyePrev[IXD(i-1, j)] + DyePrev[IXD(i+1, j)] +
                                            DyePrev[IXD(i, j-1)] + DyePrev[IXD(i, j+1)])) / (1 + 4 * a);
                }
            }
            SetBoundaryDye(DyePrev);
        }
    }

    public void AdvectVelocity(float delta)
    {
        float dt0 = delta * N;
        for (int i = 1; i <= N; i++)
        {
            for (int j = 1; j <= N; j++)
            {
                V2 xy = new V2(i, j) - dt0 * VelocityPrev[IXV(i, j)];
                //todo
                float x = xy.X;
                float y = xy.Y;
                x = MathF.Min(N + 0.5f, MathF.Max(0.5f, x));
                y = MathF.Min(N + 0.5f, MathF.Max(0.5f, y));
                int i0 = (int)x;
                int j0 = (int)y;
                int i1 = i0 + 1;
                int j1 = j0 + 1;

                float s1 = x - i0; 
                float s0 = 1 - s1;
                float t1 = y - j0;
                float t0 = 1 - t1;

                Velocity[IXV(i, j)] = s0 * (t0 * VelocityPrev[IXV(i0, j0)] + t1 * VelocityPrev[IXV(i0, j1)]) +
                              s1 * (t0 * VelocityPrev[IXV(i1, j0)] + t1 * VelocityPrev[IXV(i1, j1)]);
            }
        }
        SetBoundaryVelocity(Velocity);
    }

    public void AdvectDye(float delta)
    {
        float dt0 = delta * NBig;
        float scale = (float)N / NBig;
        for (int i = 1; i <= NBig; i++)
        {
            for (int j = 1; j <= NBig; j++)
            {
                V2 pos = new V2(
                    (i - 0.5f) * scale + 0.5f,
                    (j - 0.5f) * scale + 0.5f
                );
                V2 xy = new V2(i, j) - dt0 * BilinearAccess(Velocity, pos);
                //todo
                float x = xy.X;
                float y = xy.Y;
                x = MathF.Min(NBig + 0.5f, MathF.Max(0.5f, x));
                y = MathF.Min(NBig + 0.5f, MathF.Max(0.5f, y));
                int i0 = (int)x;
                int j0 = (int)y;
                int i1 = i0 + 1;
                int j1 = j0 + 1;

                float s1 = x - i0; 
                float s0 = 1 - s1;
                float t1 = y - j0;
                float t0 = 1 - t1;

                V4 dd = s0 * (t0 * DyePrev[IXD(i0, j0)] + t1 * DyePrev[IXD(i0, j1)]) +
                              s1 * (t0 * DyePrev[IXD(i1, j0)] + t1 * DyePrev[IXD(i1, j1)]);
                Dye[IXD(i, j)] = dd;
            }
        }
        SetBoundaryDye(Dye);
    }

    public void SetBoundaryScalar(float[] ar)
    {
        for (int i = 1; i <= N; i++)
        {
            ar[IXV(0, i)]   = ar[IXV(1, i)];
            ar[IXV(N+1, i)] =  ar[IXV(N, i)];
            ar[IXV(i, 0)]   =  ar[IXV(i, 1)];
            ar[IXV(i, N+1)] =  ar[IXV(i, N)];
        }
        ar[IXV(0, 0)]     = 0.5f * (ar[IXV(1, 0)]   + ar[IXV(0,   1)]);
        ar[IXV(0, N+1)]   = 0.5f * (ar[IXV(1, N+1)] + ar[IXV(0,   N)]);
        ar[IXV(N+1, 0)]   = 0.5f * (ar[IXV(N, 0)]   + ar[IXV(N+1, 1)]);
        ar[IXV(N+1, N+1)] = 0.5f * (ar[IXV(N, N+1)] + ar[IXV(N+1, N)]);
    }

    public void SetBoundaryVelocity(V2[] v)
    {
        for (int i = 1; i <= N; i++)
        {
            v[IXV(0, i)]   = new V2(-v[IXV(1, i)].X, v[IXV(1, i)].Y);
            v[IXV(N+1, i)] = new V2(-v[IXV(N, i)].X, v[IXV(N, i)].Y);
            v[IXV(i, 0)]   = new V2(v[IXV(i, 1)].X, -v[IXV(i, 1)].Y);
            v[IXV(i, N+1)] = new V2(v[IXV(i, N)].X, -v[IXV(i, N)].Y);
        }
        v[IXV(0, 0)]     = 0.5f * (v[IXV(1, 0)]   + v[IXV(0, 1)]);
        v[IXV(0, N+1)]   = 0.5f * (v[IXV(1, N+1)] + v[IXV(0, N)]);
        v[IXV(N+1, 0)]   = 0.5f * (v[IXV(N, 0)]   + v[IXV(N+1, 1)]);
        v[IXV(N+1, N+1)] = 0.5f * (v[IXV(N, N+1)] + v[IXV(N+1, N)]);
    }

    public void SetBoundaryDye(V4[] d)
    {
        for (int i = 1; i <= NBig; i++)
        {
            d[IXD(0, i)]      = d[IXD(1, i)];
            d[IXD(NBig+1, i)] = d[IXD(NBig, i)];
            d[IXD(i, 0)]      = d[IXD(i, 1)];
            d[IXD(i, NBig+1)] = d[IXD(i, NBig)];
        }
        d[IXD(0, 0)]           = 0.5f * (d[IXD(1, 0)]         + d[IXD(0, 1)]);
        d[IXD(0, NBig+1)]      = 0.5f * (d[IXD(1, NBig+1)]    + d[IXD(0, NBig)]);
        d[IXD(NBig+1, 0)]      = 0.5f * (d[IXD(NBig, 0)]      + d[IXD(NBig+1, 1)]);
        d[IXD(NBig+1, NBig+1)] = 0.5f * (d[IXD(NBig, NBig+1)] + d[IXD(NBig+1, NBig)]);
    }

    public void CalculateCurl(float delta)
    {
        for (int i = 1; i <= N; i++)
        {
            for (int j = 1; j <= N; j++)
            {
                Curl[IXV(i, j)] = 0.5f * ((Velocity[IXV(i+1, j)].Y - Velocity[IXV(i-1, j)].Y) - (Velocity[IXV(i, j+1)].X - Velocity[IXV(i, j-1)].X));
            }
        }
        SetBoundaryScalar(Curl);
        for (int i = 1; i <= N; i++)
        {
            for (int j = 1; j <= N; j++)
            {
                V2 gradient = 0.5f * new V2(MathF.Abs(Curl[IXV(i+1, j)]) - MathF.Abs(Curl[IXV(i-1, j)]), MathF.Abs(Curl[IXV(i, j+1)]) - MathF.Abs(Curl[IXV(i, j-1)]));
                gradient /= gradient.Length() + 0.0001f;
                V2 tangent = new V2(gradient.Y, -gradient.X);
                V2 force = tangent * Curl[IXV(i, j)] * CurlStrength; 
                Velocity[IXV(i, j)] += force * delta; 
            }
        }
    }

    public void Project(V2[] v, int steps = ProjectSteps)
    {
        float h = 1.0f / N;
        for (int i = 1; i <= N; i++)
        {
            for (int j = 1; j <= N; j++)
            {
                Divergence[IXV(i, j)] = -0.5f * h * (
                    v[IXV(i+1, j)].X - v[IXV(i-1, j)].X +
                    v[IXV(i, j+1)].Y - v[IXV(i, j-1)].Y);
                Pressure[IXV(i, j)] = 0;
            }
        }
       SetBoundaryScalar(Divergence);
       SetBoundaryScalar(Pressure);

        for (int k = 0; k < steps; k++)
        {
            for (int i = 1; i <= N; i++)
            {
                for (int j = 1; j <= N; j++)
                {
                    //todo
                    Pressure[IXV(i, j)] += 1.78f * 
                    (
                        (
                            (Divergence[IXV(i, j)] + 
                             Pressure[IXV(i-1, j)] + 
                             Pressure[IXV(i+1, j)] +
                             Pressure[IXV(i, j-1)] + 
                             Pressure[IXV(i, j+1)]) 
                        / 4.0f) 
                    - Pressure[IXV(i, j)]);
                }
            }
            SetBoundaryScalar(Pressure);
        }
        for (int i = 1; i <= N; i++)
        {
            for (int j = 1; j <= N; j++)
            {
                V2 gradient = new(
                    Pressure[IXV(i+1, j)] - Pressure[IXV(i-1, j)], 
                    Pressure[IXV(i, j+1)] - Pressure[IXV(i, j-1)]);
                v[IXV(i, j)] -= 0.5f * gradient / h; 
            }
        }        
        SetBoundaryVelocity(v);
    }

}