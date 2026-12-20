using System;
using System.Runtime.InteropServices;

namespace FluidTest;

public partial class FluidRenderer : Sprite2D
{
    private Image _dyeImage;
    private ImageTexture _dyeTexture;
    private Image _velocityImage;
    private ImageTexture _velocityTexture;
    byte[] _dyeBuffer;
    byte[] _velocityBuffer;

    private int _dyeSize;
    private int _velocitySize;

    public void Initialize(int dyeSize, int velocitySize)
    {
        _dyeSize = dyeSize;
        _velocitySize = velocitySize;

        _dyeBuffer = new byte[dyeSize * dyeSize * (sizeof(float) * 4)];
        _velocityBuffer = new byte[velocitySize * velocitySize * (sizeof(float) * 2)];

        _dyeImage = Image.CreateFromData(
            dyeSize, dyeSize,
            false,
            Image.Format.Rgbaf,
            _dyeBuffer
        );

        _velocityImage = Image.CreateFromData(
            velocitySize, velocitySize,
            false,
            Image.Format.Rgf,
            _velocityBuffer
        );

        _dyeTexture = ImageTexture.CreateFromImage(_dyeImage);
        _velocityTexture = ImageTexture.CreateFromImage(_velocityImage);

        Texture = _velocityTexture;
        TextureFilter = TextureFilterEnum.Linear;
    }

    public void Render(V4[] dye, V2[] velocity)
    {
        MemoryMarshal.AsBytes(dye.AsSpan()).CopyTo(_dyeBuffer);
        MemoryMarshal.AsBytes(velocity.AsSpan()).CopyTo(_velocityBuffer);

        _dyeImage.SetData(
            _dyeSize, _dyeSize,
            false,
            Image.Format.Rgbaf,
            _dyeBuffer
        );

        _dyeTexture.Update(_dyeImage);

        _velocityImage.SetData(
            _velocitySize, _velocitySize,
            false,
            Image.Format.Rgf,
            _velocityBuffer
        );

        _velocityTexture.Update(_velocityImage);
    }

    public Vector2 Size()
    {
        return Texture.GetSize() * Scale;
    }

    public Point MouseCoord()
    {
        Vector2 v = (((GetGlobalMousePosition() - Position) + (Size() / 2)) / Size()) * _dyeSize;
        return new Point((int)v.X, (int)v.Y);
    }
}
