using System;
using System.Numerics;
using Godot;
using V2 = System.Numerics.Vector2;
using GV2 = Godot.Vector2;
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
    float Diffusion = 0.00003f;
    int CurlStrength = 30;

    float VelocityDamping = 0.5f;
    float DensityDamping = 0.5f;

    const int DiffuseSteps = 5;
    const int ProjectSteps = 20;

    const int DefaultResolution = 100;
    const int DefaultGridRatio = 4;

    const int DefaultBrushAmount = 30;
    const int DefaultBrushSize = 20;

    float SourceAmount = 0;
    Point SourcePos = new Point(0,0);

    public readonly int N;
    public readonly int Stride;
    public readonly int GridRatio;

    public readonly int NBig;
    public readonly int StrideBig;

    public float[] Density;
    public float[] DensityPrev;

    public float[] U;
    public float[] V;

    public float[] UPrev;
    public float[] VPrev;

    public float[] Curl;

    public float[] Source;
    public float[] SourceSmall;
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

        Density = new float[sizeBig];
        DensityPrev = new float[sizeBig];

        U = new float[size];
        V = new float[size];

        UPrev = new float[size];
        VPrev = new float[size];

        Curl = new float[size];

        Source = new float[sizeBig]; 
        Array.Clear(Source); 
        SourceSmall = new float[size];
        Array.Clear(SourceSmall);
    }

    public int IX(int x, int y)
        => x + y * Stride;

    public int IXB(int x, int y)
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

    public void InsertSource(Point p, float amount = DefaultBrushAmount, float size = DefaultBrushSize)
    {
        float sizeSmall = size / GridRatio; 
        float amountSmall = amount / (GridRatio / 2);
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
                        int k = IXB(i, j);
                        Source[k] = MathF.Max(Source[k], amount * (1f - d / size));
                    }
                }
            }
        }
        HashSet<Point> betweensSmall = [];
        betweensSmall = InBetweens(LastSourcePosSmall, SourcePosSmall);
        betweensSmall.Add(SourcePosSmall);
        // SourceAmount = amount * (GridRatio * GridRatio);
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
                        int k = IX(i,j);
                        SourceSmall[k] = MathF.Max(SourceSmall[k], amountSmall * (1f - (d / sizeSmall)));
                    }
                }
            }
        }
        PenDown = true;
    }

    public void ClearPreviousAndAddSources(float delta)
    {
        Array.Clear(DensityPrev);
        Array.Clear(UPrev);
        Array.Clear(VPrev);

        AddArrays(DensityPrev, Source, StrideBig, 1);
        // UPrev[IX(SourcePos.X, SourcePos.Y)] += Input.GetLastMouseScreenVelocity().X * 1.4f;
        // VPrev[IX(SourcePos.X, SourcePos.Y)] += Input.GetLastMouseScreenVelocity().Y * 1.4f;
        AddArrays(UPrev, SourceSmall, Stride, Input.GetLastMouseScreenVelocity().X * 0.001f);
        AddArrays(VPrev, SourceSmall, Stride, Input.GetLastMouseScreenVelocity().Y * 0.001f);
        Array.Clear(Source); 
        Array.Clear(SourceSmall); 
        // DensityPrev[IX(SourcePos.X, SourcePos.Y)] += SourceAmount;
        SourceAmount = 0;
    }

    public void AddArrays(float[] ar1, float[] ar2, int stride, float delta)
    {
       int size = stride * stride; 
       for (int i = 0; i < size; i++) ar1[i] += delta * ar2[i];
    }

    public void VelocityStep(float visc, float delta)
    {
        AddArrays(U, UPrev, Stride, delta);
        AddArrays(V, VPrev, Stride, delta);

        SetBoundary(BoundaryKind.Vertical, U, N);
        SetBoundary(BoundaryKind.Horizontal, V, N);
        CalculateCurl(N, CurlStrength, delta);

        (U, UPrev) = (UPrev, U);
        Diffuse(BoundaryKind.Vertical, U, UPrev, visc, N, delta);
        (V, VPrev) = (VPrev, V);
        Diffuse(BoundaryKind.Horizontal, V, VPrev, visc, N, delta);
        Project(N);
        (U, UPrev) = (UPrev, U);
        (V, VPrev) = (VPrev, V);
        Advect(BoundaryKind.Vertical, U, UPrev, UPrev, VPrev, N, delta);
        Advect(BoundaryKind.Horizontal, V, VPrev, UPrev, VPrev, N, delta);
        Project(N);

        float damping = MathF.Exp(-VelocityDamping * delta);

        for (int i = 0; i < U.Length; i++)
        {
            U[i] *= damping;
            V[i] *= damping;
        }
    }


    public void DensityStep(float diff, float delta)
    {
        AddArrays(Density, DensityPrev, StrideBig, delta);
        (DensityPrev, Density) = (Density, DensityPrev);
        DiffuseB(0, Density, DensityPrev, diff, NBig, delta);
        (DensityPrev, Density) = (Density, DensityPrev);
        AdvectDens(0, Density, DensityPrev, U, V, NBig, delta);

        float damping = MathF.Exp(-DensityDamping * delta);

        for (int i = 0; i < Density.Length; i++)
        {
            Density[i] *= damping;
        }
    }

    public void Diffuse(BoundaryKind b, float[] ar, float[] arPrev, float diff, int n, float delta, float steps = DiffuseSteps)
    {
        arPrev.CopyTo(ar, 0);
        float a = delta * diff * n * n;

        for (int k = 0; k < steps; k++)
        {
            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= n; j++)
                {
                    ar[IX(i, j)] = (arPrev[IX(i, j)] + a * (ar[IX(i-1, j)] + ar[IX(i+1, j)] +
                                                            ar[IX(i, j-1)] + ar[IX(i, j+1)])) / (1 + 4 * a);
                }
            }
            SetBoundary(b, ar, n);
        }
    }

    public void DiffuseB(BoundaryKind b, float[] ar, float[] arPrev, float diff, int n, float delta, float steps = DiffuseSteps)
    {
        arPrev.CopyTo(ar, 0);
        float a = delta * diff * n * n;

        for (int k = 0; k < steps; k++)
        {
            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= n; j++)
                {
                    ar[IXB(i, j)] = (arPrev[IXB(i, j)] + a * (ar[IXB(i-1, j)] + ar[IXB(i+1, j)] +
                                                            ar[IXB(i, j-1)] + ar[IXB(i, j+1)])) / (1 + 4 * a);
                }
            }
            SetBoundaryB(b, ar, n);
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

        float f1 = (1f - a1) * ar[IX(x1, y1)]
                + a1 * ar[IX(x2, y1)];

        float f2 = (1f - a1) * ar[IX(x1, y2)]
                + a1 * ar[IX(x2, y2)];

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
        float f1 = (1f - a1) * ar[IX(x1, y1)] + a1 * ar[IX(x2, y1)];
        float f2 = (1f - a1) * ar[IX(x1, y2)] + a1 * ar[IX(x2, y2)];
        // if (GD.Randf() < 0.01) GD.Print(f1 + "  s  " + f2);
        return (1f - a2) * f1 + a2 * f2;
    }

    public void Advect(BoundaryKind b, float[] d, float[] dPrev, float[] u, float[] v, int n, float delta)
    {
        float dt0 = delta * n;
        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                float x = i - dt0 * u[IX(i, j)];
                float y = j - dt0 * v[IX(i, j)];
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

                d[IX(i, j)] = s0 * (t0 * dPrev[IX(i0, j0)] + t1 * dPrev[IX(i0, j1)]) +
                              s1 * (t0 * dPrev[IX(i1, j0)] + t1 * dPrev[IX(i1, j1)]);
            }
        }
        SetBoundary(b, d, n);
    }

    public void AdvectDens(BoundaryKind b, float[] d, float[] dPrev, float[] u, float[] v, int n, float delta)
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

                d[IXB(i, j)] = s0 * (t0 * dPrev[IXB(i0, j0)] + t1 * dPrev[IXB(i0, j1)]) +
                              s1 * (t0 * dPrev[IXB(i1, j0)] + t1 * dPrev[IXB(i1, j1)]);
            }
        }
        SetBoundaryB(b, d, n);
    }

    public enum BoundaryKind
    {
        None,
        Vertical,
        Horizontal,
    }

    public void SetBoundary(BoundaryKind b, float[] ar, int n)
    {
        for (int i = 1; i <= n; i++)
        {
            ar[IX(0, i)]   = b == BoundaryKind.Vertical ? -ar[IX(1, i)] : ar[IX(1, i)];
            ar[IX(n+1, i)] = b == BoundaryKind.Vertical ? -ar[IX(n, i)] : ar[IX(n, i)];
            ar[IX(i, 0)]   = b == BoundaryKind.Horizontal   ? -ar[IX(i, 1)] : ar[IX(i, 1)];
            ar[IX(i, n+1)] = b == BoundaryKind.Horizontal   ? -ar[IX(i, n)] : ar[IX(i, n)];
        }
        ar[IX(0, 0)]     = 0.5f * (ar[IX(1, 0)]   + ar[IX(0, 1)]);
        ar[IX(0, n+1)]   = 0.5f * (ar[IX(1, n+1)] + ar[IX(0, n)]);
        ar[IX(n+1, 0)]   = 0.5f * (ar[IX(n, 0)]   + ar[IX(n+1, 1)]);
        ar[IX(n+1, n+1)] = 0.5f * (ar[IX(n, n+1)] + ar[IX(n+1, n)]);
    }

    public void SetBoundaryB(BoundaryKind b, float[] ar, int n)
    {
        for (int i = 1; i <= n; i++)
        {
            ar[IXB(0, i)]   = b == BoundaryKind.Vertical ? -ar[IXB(1, i)] : ar[IXB(1, i)];
            ar[IXB(n+1, i)] = b == BoundaryKind.Vertical ? -ar[IXB(n, i)] : ar[IXB(n, i)];
            ar[IXB(i, 0)]   = b == BoundaryKind.Horizontal   ? -ar[IXB(i, 1)] : ar[IXB(i, 1)];
            ar[IXB(i, n+1)] = b == BoundaryKind.Horizontal   ? -ar[IXB(i, n)] : ar[IXB(i, n)];
        }
        ar[IXB(0, 0)]     = 0.5f * (ar[IXB(1, 0)]   + ar[IXB(0, 1)]);
        ar[IXB(0, n+1)]   = 0.5f * (ar[IXB(1, n+1)] + ar[IXB(0, n)]);
        ar[IXB(n+1, 0)]   = 0.5f * (ar[IXB(n, 0)]   + ar[IXB(n+1, 1)]);
        ar[IXB(n+1, n+1)] = 0.5f * (ar[IXB(n, n+1)] + ar[IXB(n+1, n)]);
    }

    public void CalculateCurl(int n, float strength, float delta)
    {
        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                Curl[IX(i, j)] = 0.5f * ((V[IX(i+1, j)] - V[IX(i-1, j)]) - (U[IX(i, j+1)] - U[IX(i, j-1)]));
            }
        }
        SetBoundary(BoundaryKind.None, Curl, n);
        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                V2 gradient = 0.5f * new V2(MathF.Abs(Curl[IX(i+1, j)]) - MathF.Abs(Curl[IX(i-1, j)]), MathF.Abs(Curl[IX(i, j+1)]) - MathF.Abs(Curl[IX(i, j-1)]));
                gradient /= gradient.Length() + 0.0001f;
                V2 tangent = new V2(gradient.Y, -gradient.X);
                V2 force = tangent * Curl[IX(i, j)] * strength; 
                U[IX(i, j)] += force.X * delta; 
                V[IX(i, j)] += force.Y * delta; 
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
                VPrev[IX(i, j)] = -0.5f * h * (U[IX(i+1, j)] - U[IX(i-1, j)] +
                                             V[IX(i, j+1)] - V[IX(i, j-1)]);
                UPrev[IX(i, j)] = 0;
            }
        }
       SetBoundary(BoundaryKind.None, VPrev, n);
       SetBoundary(BoundaryKind.None, UPrev, n);

        for (int k = 0; k < steps; k++)
        {
            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= n; j++)
                {
                    // UPrev[IX(i, j)] = (VPrev[IX(i, j)] + UPrev[IX(i-1, j)] + UPrev[IX(i+1, j)] +
                    //                UPrev[IX(i, j-1)] + UPrev[IX(i, j+1)]) / 4.0f;
                    UPrev[IX(i, j)] += 1.78f * (((VPrev[IX(i, j)] + UPrev[IX(i-1, j)] + UPrev[IX(i+1, j)] +
                                   UPrev[IX(i, j-1)] + UPrev[IX(i, j+1)]) / 4.0f) - UPrev[IX(i, j)]);
                }
            }
            SetBoundary(BoundaryKind.None, UPrev, n);
        }
        for (int i = 1; i <= n; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                U[IX(i, j)] -= 0.5f * (UPrev[IX(i+1, j)] - UPrev[IX(i-1, j)]) / h;
                V[IX(i, j)] -= 0.5f * (UPrev[IX(i, j+1)] - UPrev[IX(i, j-1)]) / h;
            }
        }        
        SetBoundary(BoundaryKind.Vertical, U, n);
        SetBoundary(BoundaryKind.Horizontal, V, n);
    }


    public Point RandomPoint()
    {
        return new ((int)GD.RandRange(0, Stride - 1), (int)GD.RandRange(0, Stride - 1));
    }
}