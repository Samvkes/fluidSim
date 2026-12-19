using FluidTest;
using Godot;
using System;

public partial class FluidCanvas : Node2D
{
    FluidRenderer renderer;
    FluidSolver solver;
    Label fpsCounter;
    bool mouseOver = false;

    public override void _Ready()
    {
        solver = new(100);
        renderer = (FluidRenderer)FindChild("FluidRenderer");
        fpsCounter = (Label)FindChild("FpsCounter");
        renderer.Initialize(solver.StrideBig);
    }

    public override void _Process(double delta)
    {
        fpsCounter.Text = ((int)(1 / delta)).ToString();
        if (mouseOver && Input.IsActionPressed("mk_left")) solver.InsertSource(renderer.MouseCoord());
        if (mouseOver && Input.IsActionJustReleased("mk_left")) solver.PenDown = false;

        solver.Solve((float)delta);
        renderer.Render(solver.Density);
        // test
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
}
