using Dawnsbury.Auxiliary;
using Dawnsbury.Display.Illustrations;
using Dawnsbury.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Dawnsbury.Mods.MoreArchetypes;

/// <summary>
/// Creates an illustration that combines a left and a right half into one, cropping the two rather than scaling or stretching.
/// </summary>
/// <remarks>Credits go to https://stackoverflow.com/questions/16137500/cropping-texture2d-on-all-sides-in-xna-c-sharp</remarks>
public record TwoFaceIllustration(Illustration Left, Illustration Right, Illustration Fallback) : Illustration
{
    public override string IllustrationAsIconString => Right.IllustrationAsIconString;

    public Illustration Left { get; init; } = Left;
    public Illustration Right { get; init; } = Right;

    public override void DrawImage(Rectangle rectangle, Color? color, bool scale, bool scaleUp, Color? scaleBgColor)
    {
        if (TextureFromIllustration(Left) is not { } leftTex || TextureFromIllustration(Right) is not { } rightTex)
        {
            Fallback.DrawImage(rectangle, color, scale, scaleUp, scaleBgColor);
            return;
        }
        
        // Shift left half to be slightly larger, if texture wouldn't fill space
        int pixelGap = rectangle.Width - (rectangle.Width / 2 * 2);
        
        Rectangle leftBox = new Rectangle(rectangle.X, rectangle.Y, rectangle.Width / 2 + pixelGap, rectangle.Height);
        Rectangle rightBox = new Rectangle(leftBox.Right, rectangle.Y, rectangle.Width / 2, rectangle.Height);

        Rectangle leftHalf = new Rectangle(0, 0, leftTex.Width / 2, leftTex.Height);
        Rectangle rightHalf = new Rectangle(rightTex.Width / 2, 0, rightTex.Width / 2, rightTex.Height);
        
        Primitives.SpriteBatch.Draw(leftTex, Primitives.Scale(leftBox), leftHalf, color ?? Color.White);
        Primitives.SpriteBatch.Draw(rightTex, Primitives.Scale(rightBox), rightHalf, color ?? Color.White);
    }

    public override void DrawImageNative(Rectangle rectangle, Color? color, bool scale, bool scaleUp, Color? scaleBgColor)
    {
        if (TextureFromIllustration(Left) is not { } leftTex || TextureFromIllustration(Right) is not { } rightTex)
        {
            Fallback.DrawImageNative(rectangle, color, scale, scaleUp, scaleBgColor);
            return;
        }
        
        // Shift left half to be slightly larger, if texture wouldn't fill space
        int pixelGap = rectangle.Width - (rectangle.Width / 2 * 2);
        
        Rectangle leftBox = new Rectangle(rectangle.X, rectangle.Y, rectangle.Width / 2 + pixelGap, rectangle.Height);
        Rectangle rightBox = new Rectangle(leftBox.Right, rectangle.Y, rectangle.Width / 2, rectangle.Height);

        Rectangle leftHalf = new Rectangle(0, 0, leftTex.Width / 2, leftTex.Height);
        Rectangle rightHalf = new Rectangle(rightTex.Width / 2, 0, rightTex.Width / 2, rightTex.Height);
        
        Primitives.SpriteBatch.Draw(leftTex, leftBox, leftHalf, color ?? Color.White);
        Primitives.SpriteBatch.Draw(rightTex, rightBox, rightHalf, color ?? Color.White);
    }

    public static Texture2D? TextureFromIllustration(Illustration illustration)
    {
        switch (illustration)
        {
            case SimpleIllustration simple:
                return Assets.TextureFromNameWait(simple.IllustrationName);
            case ModdedIllustration mod:
                return Assets.TextureFromModdedIllustrationWait(mod.Filename);
            case CustomPortraitIllustration cus:
                return Assets.TextureFromCustomPortraitFilename(cus.FullFilename);
            case CornerIllustration corn:
                return TextureFromIllustration(corn.Bottom);
            case EtherealJauntIllustration eth:
                return TextureFromIllustration(eth.Illustration);
            case DirectPathIllustration dir:
                return Assets.TextureFromDirectPathIllustration(dir.Filename);
            case AlphaIllustration alph:
                return TextureFromIllustration(alph.InnerIllustration);
            case TintedIllustration tint:
                return Assets.TextureFromNameWait(tint.IllustrationName);
            case SpiderIllustration spider:
                return TextureFromIllustration(PlayerProfile.Instance.ArachnophobiaMode
                    ? spider.ArachnophobiaModeIllustration
                    : spider.StandardIllustration);
            case SideBySideIllustration side:
                return TextureFromIllustration(side.Right);
            default:
                return null;
        }
    }
}