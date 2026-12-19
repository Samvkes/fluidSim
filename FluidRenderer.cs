using Godot;
using System;

namespace FluidTest;

public partial class FluidRenderer : Sprite2D
{
    private Image _image;
    private ImageTexture _texture;
    private byte[] _buffer;

    private int _size;

    public void Initialize(int size)
    {
        _size = size;

        _buffer = new byte[size * size * sizeof(float)];

        _image = Image.CreateFromData(
            size, size,
            false,
            Image.Format.Rf,
            _buffer
        );

        _texture = ImageTexture.CreateFromImage(_image);

        Texture = _texture;
        TextureFilter = TextureFilterEnum.Linear;
    }

    public void Render(float[] density)
    {
        Buffer.BlockCopy(
            density, 0,
            _buffer, 0,
            _buffer.Length
        );

        _image.SetData(
            _size, _size,
            false,
            Image.Format.Rf,
            _buffer
        );

        _texture.Update(_image);
    }

    public Vector2 Size()
    {
        return Texture.GetSize() * Scale;
    }

    public Point MouseCoord()
    {
        Vector2 v = (((GetGlobalMousePosition() - Position) + (Size() / 2)) / Size()) * _size;
        return new Point((int)v.X, (int)v.Y);
    }
}
