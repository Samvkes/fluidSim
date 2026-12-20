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
    float Viscosity = 0.0001f;
    float Diffusion = 0.00001f;
    int CurlStrength = 30;

    float VelocityDamping = 0.6f;
    float DensityDamping = 0.3f;

    const int DiffuseSteps = 0;
    const int ProjectSteps = 20;

    const int DefaultResolution = 200;
    const int DefaultGridRatio = 3;

    const float DefaultDensityAmount = 40;
    const float defaultVelocityMultiplyer = 20;
    const float DefaultBrushSize = 20;

    float SourceAmount = 0;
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

    public void Solve(float delta)
    {
        ClearPreviousAndAddSources(delta);
        VelocityStep(Viscosity, delta);
        DensityStep(Diffusion, delta);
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

        AddDyeArrays(DyePrev, DyeSource);
        AddVelocityArrays(VelocityPrev, VelocitySource);

        Array.Clear(DyeSource); 
        Array.Clear(VelocitySource); 
        SourceAmount = 0;
    }

    public void AddDyeArrays(V4[] ar1, V4[] ar2)
    {
       int size = StrideBig * StrideBig; 
       for (int i = 0; i < size; i++) ar1[i] += ar2[i];
    }

    public void AddVelocityArrays(V2[] ar1, V2[] ar2)
    {
       int size = Stride * Stride; 
       for (int i = 0; i < size; i++) ar1[i] += ar2[i];
    }

    public void VelocityStep(float visc, float delta)
    {
        AddVelocityArrays(Velocity, VelocityPrev);

        SetBoundaryVelocity(BoundaryKind.Vertical, U, N);
        SetBoundaryVelocity(BoundaryKind.Horizontal, V, N);
        CalculateCurl(N, CurlStrength, delta);

        (Velocity, VelocityPrev) = (VelocityPrev, Velocity);
        DiffuseVelocity(BoundaryKind.Vertical, U, UPrev, visc, N, delta);
        DiffuseVelocity(BoundaryKind.Horizontal, V, VPrev, visc, N, delta);
        Project(N);

        (Velocity, VelocityPrev) = (VelocityPrev, Velocity);
        AdvectVelocity(BoundaryKind.Vertical, U, UPrev, UPrev, VPrev, N, delta);
        AdvectVelocity(BoundaryKind.Horizontal, V, VPrev, UPrev, VPrev, N, delta);
        Project(N);

        float damping = MathF.Exp(-VelocityDamping * delta);
        for (int i = 0; i < Velocity.Length; i++)
        {
            Velocity[i] *= damping;
        }
    }

    public void DensityStep(float diff, float delta)
    {
        AddDyeArrays(Dye, DyePrev, delta);
        (DyePrev, Dye) = (Dye, DyePrev);
        DiffuseDye(0, Dye, DyePrev, diff, NBig, delta);
        (DyePrev, Dye) = (Dye, DyePrev);

        AdvectDye(0, Dye, DyePrev, U, V, NBig, delta);
        // DyeToRgb(Dye, DyePrev);

        float damping = MathF.Exp(-DensityDamping * delta);
        for (int i = 0; i < Dye.Length; i++)
        {
            Dye[i] *= damping;
        }
    }

    public void DiffuseVelocity(BoundaryKind b, float[] ar, float[] arPrev, float diff, int n, float delta, float steps = DiffuseSteps)
    {
        arPrev.CopyTo(ar, 0);
        float a = delta * diff * n * n;

        for (int k = 0; k < steps; k++)
        {
            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= n; j++)
                {
                    ar[IXV(i, j)] = (arPrev[IXV(i, j)] + a * (ar[IXV(i-1, j)] + ar[IXV(i+1, j)] +
                                                            ar[IXV(i, j-1)] + ar[IXV(i, j+1)])) / (1 + 4 * a);
                }
            }
            SetBoundaryVelocity(b, ar, n);
        }
    }

    public void DiffuseDye(BoundaryKind b, V4[] ar, V4[] arPrev, float diff, int n, float delta, float steps = DiffuseSteps)
    {
        arPrev.CopyTo(ar, 0);
        float a = delta * diff * n * n;

        for (int k = 0; k < steps; k++)
        {
            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= n; j++)
                {
                    ar[IXD(i, j)] = (arPrev[IXD(i, j)] + a * (ar[IXD(i-1, j)] + ar[IXD(i+1, j)] +
                                                            ar[IXD(i, j-1)] + ar[IXD(i, j+1)])) / (1 + 4 * a);
                }
            }
            SetBoundaryDye(b, ar, n);
        }
    }

    float BilinearAccess(float[] ar, V2 where)
    {
        int x1 = (int)MathF.Floor(where.X);
        int x2 = x1 + 1;
        float a1 = where.X - x1;

        int y1 = (int)MathF.Floor(where.Y);
        int y2 = y1 + 1;
        float a2 = where.Y - y1;

        float f1 = (1f - a1) * ar[IXV(x1, y1)]
                + a1 * ar[IXV(x2, y1)];

        float f2 = (1f - a1) * ar[IXV(x1, y2)]
                + a1 * ar[IXV(x2, y2)];

        return (1f - a2) * f1 + a2 * f2;
    }

    float BilinearAccess2(float[] ar, int size, V2 where)
    {
        int x1 = (int)MathF.Floor(size * where.X);
        int x2 = (int)MathF.Ceiling(size * where.X);
        float a1 = size * where.X - x1;
        int y1 = (int)MathF.Floor(size * where.Y);
        int y2 = (int)MathF.Ceiling(size * where.Y);
        float a2 = size * where.Y - y1;
        float f1 = (1f - a1) * ar[IXV(x1, y1)] + a1 * ar[IXV(x2, y1)];
        float f2 = (1f - a1) * ar[IXV(x1, y2)] + a1 * ar[IXV(x2, y2)];
        // if (GD.Randf() < 0.01) GD.Print(f1 + "  s  " + f2);
        return (1f - a2) * f1 + a2 * f2;
    }

    public void AdvectVelocity(BoundaryKind b, float[] d, float[] dPrev, float[] u, float[] v, int n, float delta)
    {
        float dt0 = delta * n;
        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                float x = i - dt0 * u[IXV(i, j)];
                float y = j - dt0 * v[IXV(i, j)];
                x = MathF.Min(n + 0.5f, MathF.Max(0.5f, x));
                y = MathF.Min(n + 0.5f, MathF.Max(0.5f, y));
                int i0 = (int)x;
                int j0 = (int)y;
                int i1 = i0 + 1;
                int j1 = j0 + 1;

                float s1 = x - i0; 
                float s0 = 1 - s1;
                float t1 = y - j0;
                float t0 = 1 - t1;

                d[IXV(i, j)] = s0 * (t0 * dPrev[IXV(i0, j0)] + t1 * dPrev[IXV(i0, j1)]) +
                              s1 * (t0 * dPrev[IXV(i1, j0)] + t1 * dPrev[IXV(i1, j1)]);
            }
        }
        SetBoundaryVelocity(b, d, n);
    }

    public void AdvectDye(BoundaryKind b, V4[] d, V4[] dPrev, float[] u, float[] v, int n, float delta)
    {
        float dt0 = delta * n;
        float scale = (float)N / n;
        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                V2 pos = new V2(
                    (i - 0.5f) * scale + 0.5f,
                    (j - 0.5f) * scale + 0.5f
                );
                float x = i - dt0 * BilinearAccess(u, pos);
                float y = j - dt0 * BilinearAccess(v, pos);
                // float x = i - dt0 * BilinearAccess(u, N + 2, new V2((float)i / (n+2), (float)j / (n+2)));
                // float y = j - dt0 * BilinearAccess(v, N + 2, new V2((float)i / (n+2), (float)j / (n+2)));
                // float x = i - dt0 * u[IX(i, j)];
                // float y = j - dt0 * v[IX(i, j)];
                x = MathF.Min(n + 0.5f, MathF.Max(0.5f, x));
                y = MathF.Min(n + 0.5f, MathF.Max(0.5f, y));
                int i0 = (int)x;
                int j0 = (int)y;
                int i1 = i0 + 1;
                int j1 = j0 + 1;

                float s1 = x - i0; 
                float s0 = 1 - s1;
                float t1 = y - j0;
                float t0 = 1 - t1;

                // d[IXD(i, j)] = s0 * (t0 * dPrev[IXD(i0, j0)] + t1 * dPrev[IXD(i0, j1)]) +
                //               s1 * (t0 * dPrev[IXD(i1, j0)] + t1 * dPrev[IXD(i1, j1)]);

                V4 dd = s0 * (t0 * dPrev[IXD(i0, j0)] + t1 * dPrev[IXD(i0, j1)]) +
                              s1 * (t0 * dPrev[IXD(i1, j0)] + t1 * dPrev[IXD(i1, j1)]);
                d[IXD(i, j)] = dd;
            }
        }
        SetBoundaryDye(b, d, n);
    }

    public enum BoundaryKind
    {
        None,
        Vertical,
        Horizontal,
    }

    public void SetBoundaryVelocity(BoundaryKind b, float[] ar, int n)
    {
        for (int i = 1; i <= n; i++)
        {
            ar[IXV(0, i)]   = b == BoundaryKind.Vertical ? -ar[IXV(1, i)] : ar[IXV(1, i)];
            ar[IXV(n+1, i)] = b == BoundaryKind.Vertical ? -ar[IXV(n, i)] : ar[IXV(n, i)];
            ar[IXV(i, 0)]   = b == BoundaryKind.Horizontal   ? -ar[IXV(i, 1)] : ar[IXV(i, 1)];
            ar[IXV(i, n+1)] = b == BoundaryKind.Horizontal   ? -ar[IXV(i, n)] : ar[IXV(i, n)];
        }
        ar[IXV(0, 0)]     = 0.5f * (ar[IXV(1, 0)]   + ar[IXV(0, 1)]);
        ar[IXV(0, n+1)]   = 0.5f * (ar[IXV(1, n+1)] + ar[IXV(0, n)]);
        ar[IXV(n+1, 0)]   = 0.5f * (ar[IXV(n, 0)]   + ar[IXV(n+1, 1)]);
        ar[IXV(n+1, n+1)] = 0.5f * (ar[IXV(n, n+1)] + ar[IXV(n+1, n)]);
    }

    public void SetBoundaryDye(BoundaryKind b, V4[] ar, int n)
    {
        for (int i = 1; i <= n; i++)
        {
            ar[IXD(0, i)]   = b == BoundaryKind.Vertical ? -ar[IXD(1, i)] : ar[IXD(1, i)];
            ar[IXD(n+1, i)] = b == BoundaryKind.Vertical ? -ar[IXD(n, i)] : ar[IXD(n, i)];
            ar[IXD(i, 0)]   = b == BoundaryKind.Horizontal   ? -ar[IXD(i, 1)] : ar[IXD(i, 1)];
            ar[IXD(i, n+1)] = b == BoundaryKind.Horizontal   ? -ar[IXD(i, n)] : ar[IXD(i, n)];
        }
        ar[IXD(0, 0)]     = 0.5f * (ar[IXD(1, 0)]   + ar[IXD(0, 1)]);
        ar[IXD(0, n+1)]   = 0.5f * (ar[IXD(1, n+1)] + ar[IXD(0, n)]);
        ar[IXD(n+1, 0)]   = 0.5f * (ar[IXD(n, 0)]   + ar[IXD(n+1, 1)]);
        ar[IXD(n+1, n+1)] = 0.5f * (ar[IXD(n, n+1)] + ar[IXD(n+1, n)]);
    }

    public void CalculateCurl(int n, float strength, float delta)
    {
        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                Curl[IXV(i, j)] = 0.5f * ((V[IXV(i+1, j)] - V[IXV(i-1, j)]) - (U[IXV(i, j+1)] - U[IXV(i, j-1)]));
            }
        }
        SetBoundaryVelocity(BoundaryKind.None, Curl, n);
        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                V2 gradient = 0.5f * new V2(MathF.Abs(Curl[IXV(i+1, j)]) - MathF.Abs(Curl[IXV(i-1, j)]), MathF.Abs(Curl[IXV(i, j+1)]) - MathF.Abs(Curl[IXV(i, j-1)]));
                gradient /= gradient.Length() + 0.0001f;
                V2 tangent = new V2(gradient.Y, -gradient.X);
                V2 force = tangent * Curl[IXV(i, j)] * strength; 
                U[IXV(i, j)] += force.X * delta; 
                V[IXV(i, j)] += force.Y * delta; 
            }
        }
    }

    public void Project(int n, int steps = ProjectSteps)
    {
        float h = 1.0f / n;
        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                VPrev[IXV(i, j)] = -0.5f * h * (U[IXV(i+1, j)] - U[IXV(i-1, j)] +
                                             V[IXV(i, j+1)] - V[IXV(i, j-1)]);
                UPrev[IXV(i, j)] = 0;
            }
        }
       SetBoundaryVelocity(BoundaryKind.None, VPrev, n);
       SetBoundaryVelocity(BoundaryKind.None, UPrev, n);

        for (int k = 0; k < steps; k++)
        {
            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= n; j++)
                {
                    // UPrev[IX(i, j)] = (VPrev[IX(i, j)] + UPrev[IX(i-1, j)] + UPrev[IX(i+1, j)] +
                    //                UPrev[IX(i, j-1)] + UPrev[IX(i, j+1)]) / 4.0f;
                    UPrev[IXV(i, j)] += 1.78f * (((VPrev[IXV(i, j)] + UPrev[IXV(i-1, j)] + UPrev[IXV(i+1, j)] +
                                   UPrev[IXV(i, j-1)] + UPrev[IXV(i, j+1)]) / 4.0f) - UPrev[IXV(i, j)]);
                }
            }
            SetBoundaryVelocity(BoundaryKind.None, UPrev, n);
        }
        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                U[IXV(i, j)] -= 0.5f * (UPrev[IXV(i+1, j)] - UPrev[IXV(i-1, j)]) / h;
                V[IXV(i, j)] -= 0.5f * (UPrev[IXV(i, j+1)] - UPrev[IXV(i, j-1)]) / h;
            }
        }        
        SetBoundaryVelocity(BoundaryKind.Vertical, U, n);
        SetBoundaryVelocity(BoundaryKind.Horizontal, V, n);
    }


    public Point RandomPoint()
    {
        return new ((int)GD.RandRange(0, Stride - 1), (int)GD.RandRange(0, Stride - 1));
    }
}