using FluidTest;
using System;

namespace FluidTest;

public partial class FluidCanvas : Node2D
{
    FluidRenderer renderer;
    FluidSolver solver;
    Label fpsCounter;
    bool mouseOver = false;
    V3 dye = new(1f,0,0);

    public override void _Ready()
    {
        solver = new();
        renderer = (FluidRenderer)FindChild("FluidRenderer");
        fpsCounter = (Label)FindChild("FpsCounter");
        renderer.Initialize(solver.StrideBig);
    }

    public override void _Process(double delta)
    {
        fpsCounter.Text = ((int)(1 / delta)).ToString();
        if (mouseOver && Input.IsActionPressed("mk_left")) solver.InsertSource(renderer.MouseCoord(), dye);
        if (mouseOver && Input.IsActionJustReleased("mk_left")) 
        {
            solver.PenDown = false;
            dye = RandomDye();
        }

        solver.Solve((float)delta);
        renderer.Render(solver.Dye);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Input.IsKeyPressed(Key.Escape)) GetTree().Quit();
    }

    public void _on_area_2d_mouse_entered()
    {
        mouseOver = true;
    }

    public void _on_area_2d_mouse_exited()
    {
        mouseOver = false;
    }

    V3 RandomDye()
    {
        float r = GD.Randf();
        float g = (float)GD.RandRange(0f, 1f - r);
        return new V3(r, g, 1f - (r + g)) * 1.5f;
    }

    V3 RandomDye2()
    {
        V3 d = new(0,0,1);
        float rand = GD.Randf();
        if (rand > 0.66f) d = new(0,1,0);
        else if (rand > 0.33f) d = new(1,0,1);
        return d;
    }
}
