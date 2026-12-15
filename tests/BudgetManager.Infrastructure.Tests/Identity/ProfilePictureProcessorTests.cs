using BudgetManager.Application.Common;
using BudgetManager.Application.Common.Errors;
using BudgetManager.Application.Features.User.Common;
using BudgetManager.Infrastructure.Identity;
using SkiaSharp;
using Xunit;

namespace BudgetManager.Infrastructure.Tests.Identity;

public sealed class ProfilePictureProcessorTests
{
    [Theory]
    [InlineData(1, "RGBW")]
    [InlineData(2, "GRWB")]
    [InlineData(3, "WBGR")]
    [InlineData(4, "BWRG")]
    [InlineData(5, "RBGW")]
    [InlineData(6, "BRWG")]
    [InlineData(7, "WGBR")]
    [InlineData(8, "GWRB")]
    public void Process_AppliesExifOrientationBeforeCenterCrop(int orientation, string expectedCorners)
    {
        using var bitmap = new SKBitmap(160, 120);
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint();
        var colors = new[] { SKColors.Red, SKColors.Lime, SKColors.Blue, SKColors.White };
        for (var i = 0; i < colors.Length; i++)
        {
            paint.Color = colors[i];
            canvas.DrawRect(i % 2 * 80, i / 2 * 60, 80, 60, paint);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 95);
        var picture = new UserProfilePicture(AddExifOrientation(jpeg.ToArray(), (ushort)orientation),
            SupportedPictureFormats.JpgContentType);

        var result = _processor.Process(picture, TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
        using var output = SKBitmap.Decode(result.Value.Content);
        for (var i = 0; i < 4; i++)
        {
            var pixel = output.GetPixel(128 + i % 2 * 256, 128 + i / 2 * 256);
            var expected = colors["RGBW".IndexOf(expectedCorners[i])];
            // JPEG and WebP compression can slightly shift each channel.
            Assert.InRange(Math.Abs(pixel.Red - expected.Red), 0, 15);
            Assert.InRange(Math.Abs(pixel.Green - expected.Green), 0, 15);
            Assert.InRange(Math.Abs(pixel.Blue - expected.Blue), 0, 15);
        }
    }

    private readonly ProfilePictureProcessor _processor =
        new();

    [Theory]
    [InlineData(120, 80)]
    [InlineData(80, 120)]
    public void Process_WhenImageIsRectangular_KeepsOnlyTheCenteredSquare(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Black);
        var size = Math.Min(width, height);
        using var paint = new SKPaint { Color = SKColors.White };
        canvas.DrawRect((width - size) / 2f, (height - size) / 2f, size, size, paint);
        canvas.Flush();
        using var source = SKImage.FromBitmap(bitmap);
        using var png = source.Encode(SKEncodedImageFormat.Png, 100);
        var picture = new UserProfilePicture(png.ToArray(), SupportedPictureFormats.PngContentType);

        var result = _processor.Process(picture, TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
        using var output = SKBitmap.Decode(result.Value.Content);
        foreach (var (x, y) in new[] { (16, 16), (496, 16), (16, 496), (496, 496) })
        {
            var pixel = output.GetPixel(x, y);
            Assert.Equal(255, pixel.Alpha);
            Assert.InRange(pixel.Red, 235, 255);
            Assert.InRange(pixel.Green, 235, 255);
            Assert.InRange(pixel.Blue, 235, 255);
        }
    }

    [Fact]
    public void Process_WhenAlreadyCancelled_CancelsBeforeValidatingImageBytes()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.Cancel();
        var picture = new UserProfilePicture([0, 1, 2], SupportedPictureFormats.PngContentType);

        Assert.Throws<OperationCanceledException>(() => _processor.Process(picture, source.Token));
    }

    [Fact]
    public void Process_WhenPngIsValid_Produces512SquareWebp()
    {
        // Arrange

        var source =
            CreateImage(
                800,
                600,
                SKEncodedImageFormat.Png);

        var picture =
            new UserProfilePicture(
                source,
                SupportedPictureFormats.PngContentType);

        var cancellationToken =
            TestContext.Current.CancellationToken;

        // Act

        var result =
            _processor.Process(
                picture,
                cancellationToken);

        // Assert

        Assert.True(
            result.IsValid);

        Assert.Empty(
            result.Errors);

        Assert.Equal(
            SupportedPictureFormats.WebpContentType,
            result.Value.ContentType);

        using var data =
            SKData.CreateCopy(
                result.Value.Content);

        using var codec =
            SKCodec.Create(
                data);

        Assert.NotNull(
            codec);

        Assert.Equal(
            SKEncodedImageFormat.Webp,
            codec.EncodedFormat);

        Assert.Equal(
            512,
            codec.Info.Width);

        Assert.Equal(
            512,
            codec.Info.Height);
    }

    [Fact]
    public void Process_WhenJpegIsValid_ProducesWebp()
    {
        // Arrange

        var source =
            CreateImage(
                640,
                640,
                SKEncodedImageFormat.Jpeg);

        var picture =
            new UserProfilePicture(
                source,
                SupportedPictureFormats.JpgContentType);

        var cancellationToken =
            TestContext.Current.CancellationToken;

        // Act

        var result =
            _processor.Process(
                picture,
                cancellationToken);

        // Assert

        Assert.True(
            result.IsValid);

        Assert.Equal(
            SupportedPictureFormats.WebpContentType,
            result.Value.ContentType);
    }

    [Fact]
    public void Process_WhenWebpIsValid_Produces512SquareWebp()
    {
        // Arrange

        var source =
            CreateImage(
                700,
                900,
                SKEncodedImageFormat.Webp);

        var picture =
            new UserProfilePicture(
                source,
                SupportedPictureFormats.WebpContentType);

        var cancellationToken =
            TestContext.Current.CancellationToken;

        // Act

        var result =
            _processor.Process(
                picture,
                cancellationToken);

        // Assert

        Assert.True(
            result.IsValid);

        using var data =
            SKData.CreateCopy(
                result.Value.Content);

        using var codec =
            SKCodec.Create(
                data);

        Assert.NotNull(
            codec);

        Assert.Equal(
            SKEncodedImageFormat.Webp,
            codec.EncodedFormat);

        Assert.Equal(
            512,
            codec.Info.Width);

        Assert.Equal(
            512,
            codec.Info.Height);
    }

    [Fact]
    public void Process_WhenBytesAreNotAnImage_ReturnsInvalidError()
    {
        // Arrange

        var picture =
            new UserProfilePicture(
                [1, 2, 3, 4, 5],
                SupportedPictureFormats.PngContentType);

        var cancellationToken =
            TestContext.Current.CancellationToken;

        // Act

        var result =
            _processor.Process(
                picture,
                cancellationToken);

        // Assert

        Assert.False(
            result.IsValid);

        Assert.Contains(
            result.Errors,
            x => x.Code == ErrorCodes.UserProfilePictureInvalid && x.Message == "Invalid profile picture.");
    }

    [Fact]
    public void Process_WhenThePngHeaderIsValidButTheImageDataIsCorrupt_ReturnsInvalidError()
    {
        var source = CreateImage(96, 96, SKEncodedImageFormat.Png);
        var imageData = source.AsSpan().IndexOf("IDAT"u8);
        Assert.True(imageData >= 0);
        // Keep the PNG structure and dimensions intact while invalidating the zlib header.
        source[imageData + 4] = 0xff;
        using var data = SKData.CreateCopy(source);
        using var codec = SKCodec.Create(data);
        Assert.NotNull(codec);
        Assert.Equal((96, 96), (codec.Info.Width, codec.Info.Height));

        var result = _processor.Process(new UserProfilePicture(source, SupportedPictureFormats.PngContentType),
            TestContext.Current.CancellationToken);

        var error = Assert.Single(result.Errors);
        Assert.Equal((ErrorCodes.UserProfilePictureInvalid, "Invalid profile picture."), error);
    }

    [Fact]
    public void Process_WhenEncodedFormatIsUnsupported_ReturnsExpectedError()
    {
        // Arrange

        var gif =
            Convert.FromBase64String(
                "R0lGODlhAQABAIAAAAAAAP///ywAAAAAAQABAAACAUwAOw==");

        var picture =
            new UserProfilePicture(
                gif,
                "image/gif");

        var cancellationToken =
            TestContext.Current.CancellationToken;

        // Act

        var result =
            _processor.Process(
                picture,
                cancellationToken);

        // Assert

        Assert.False(
            result.IsValid);

        Assert.Contains(
            result.Errors,
            x => x.Code == ErrorCodes.UserProfilePictureFormatUnsupported && x.Message.Contains("format is not supported", StringComparison.Ordinal));
    }

    [Fact]
    public void Process_WhenDeclaredContentTypeDoesNotMatchImage_ReturnsInvalidError()
    {
        // Arrange

        var source =
            CreateImage(
                512,
                512,
                SKEncodedImageFormat.Png);

        var picture =
            new UserProfilePicture(
                source,
                SupportedPictureFormats.JpgContentType);

        var cancellationToken =
            TestContext.Current.CancellationToken;

        // Act

        var result =
            _processor.Process(
                picture,
                cancellationToken);

        // Assert

        Assert.False(
            result.IsValid);

        Assert.Contains(
            result.Errors,
            x => x.Code == ErrorCodes.UserProfilePictureInvalid && x.Message.Contains("does not match", StringComparison.Ordinal));
    }

    [Fact]
    public void Process_WhenDimensionsAreTooSmall_ReturnsExpectedError()
    {
        // Arrange

        var source =
            CreateImage(
                63,
                64,
                SKEncodedImageFormat.Png);

        var picture =
            new UserProfilePicture(
                source,
                SupportedPictureFormats.PngContentType);

        var cancellationToken =
            TestContext.Current.CancellationToken;

        // Act

        var result =
            _processor.Process(
                picture,
                cancellationToken);

        // Assert

        Assert.False(
            result.IsValid);

        Assert.Contains(
            result.Errors,
            x => x.Code == ErrorCodes.UserProfilePictureDimensionsTooSmall && x.Message.Contains("too small", StringComparison.Ordinal));
    }

    [Fact]
    public void Process_WhenDimensionsAreTooLarge_ReturnsExpectedError()
    {
        // Arrange

        var source =
            CreateImage(
                4097,
                64,
                SKEncodedImageFormat.Png);

        var picture =
            new UserProfilePicture(
                source,
                SupportedPictureFormats.PngContentType);

        var cancellationToken =
            TestContext.Current.CancellationToken;

        // Act

        var result =
            _processor.Process(
                picture,
                cancellationToken);

        // Assert

        Assert.False(
            result.IsValid);

        Assert.Contains(
            result.Errors,
            x => x.Code == ErrorCodes.UserProfilePictureDimensionsTooLarge && x.Message.Contains("too large", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(64, 64)]
    [InlineData(4096, 64)]
    [InlineData(64, 4096)]
    public void Process_WhenDimensionsAreOnAcceptedBoundaries_IsValid(
        int width,
        int height)
    {
        // Arrange

        var source =
            CreateImage(
                width,
                height,
                SKEncodedImageFormat.Png);

        var picture =
            new UserProfilePicture(
                source,
                SupportedPictureFormats.PngContentType);

        var cancellationToken =
            TestContext.Current.CancellationToken;

        // Act

        var result =
            _processor.Process(
                picture,
                cancellationToken);

        // Assert

        Assert.True(
            result.IsValid);
    }

    [Fact]
    public void Process_WhenJpegContainsOrientationMetadata_ProcessesImageSuccessfully()
    {
        // Arrange

        var source =
            AddExifOrientation(
                CreateImage(
                    100,
                    200,
                    SKEncodedImageFormat.Jpeg),
                orientation: 6);

        using var sourceData =
            SKData.CreateCopy(
                source);

        using var sourceCodec =
            SKCodec.Create(
                sourceData);

        Assert.NotNull(
            sourceCodec);

        Assert.Equal(
            SKEncodedOrigin.RightTop,
            sourceCodec.EncodedOrigin);

        var picture =
            new UserProfilePicture(
                source,
                SupportedPictureFormats.JpgContentType);

        var cancellationToken =
            TestContext.Current.CancellationToken;

        // Act

        var result =
            _processor.Process(
                picture,
                cancellationToken);

        // Assert

        Assert.True(
            result.IsValid);

        using var outputData =
            SKData.CreateCopy(
                result.Value.Content);

        using var outputCodec =
            SKCodec.Create(
                outputData);

        Assert.NotNull(
            outputCodec);

        Assert.Equal(
            512,
            outputCodec.Info.Width);

        Assert.Equal(
            512,
            outputCodec.Info.Height);
    }

    [Fact]
    public void Process_WhenCancellationIsRequested_ThrowsOperationCanceledException()
    {
        // Arrange

        var source =
            CreateImage(
                512,
                512,
                SKEncodedImageFormat.Png);

        var picture =
            new UserProfilePicture(
                source,
                SupportedPictureFormats.PngContentType);

        using var cancellationTokenSource =
            new CancellationTokenSource();

        cancellationTokenSource.Cancel();

        // Act

        var action = () =>
            _processor.Process(
                picture,
                cancellationTokenSource.Token);

        // Assert

        Assert.Throws<OperationCanceledException>(
            action);
    }

    [Fact]
    public void Process_WhenPictureIsNull_ThrowsArgumentNullException()
    {
        // Arrange

        var cancellationToken =
            TestContext.Current.CancellationToken;

        // Act

        var action = () =>
            _processor.Process(
                null!,
                cancellationToken);

        // Assert

        Assert.Throws<ArgumentNullException>(
            action);
    }

    private static byte[] CreateImage(
        int width,
        int height,
        SKEncodedImageFormat format)
    {
        using var bitmap =
            new SKBitmap(
                width,
                height,
                SKColorType.Rgba8888,
                SKAlphaType.Premul);

        bitmap.Erase(
            SKColors.CornflowerBlue);

        using var image =
            SKImage.FromBitmap(
                bitmap);

        using var encoded =
            image.Encode(
                format,
                90);

        Assert.NotNull(
            encoded);

        return encoded.ToArray();
    }

    private static byte[] AddExifOrientation(
        byte[] jpeg,
        ushort orientation)
    {
        Assert.True(
            jpeg.Length >= 2
            && jpeg[0] == 0xFF
            && jpeg[1] == 0xD8);

        byte[] exifPayload =
        [
            0x45, 0x78, 0x69, 0x66, 0x00, 0x00,
            0x49, 0x49, 0x2A, 0x00,
            0x08, 0x00, 0x00, 0x00,
            0x01, 0x00,
            0x12, 0x01,
            0x03, 0x00,
            0x01, 0x00, 0x00, 0x00,
            (byte)(orientation & 0xFF),
            (byte)(orientation >> 8),
            0x00, 0x00,
            0x00, 0x00, 0x00, 0x00
        ];

        var segmentLength =
            exifPayload.Length + 2;

        var result =
            new byte[
                jpeg.Length
                + exifPayload.Length
                + 4];

        result[0] =
            0xFF;

        result[1] =
            0xD8;

        result[2] =
            0xFF;

        result[3] =
            0xE1;

        result[4] =
            (byte)(segmentLength >> 8);

        result[5] =
            (byte)(segmentLength & 0xFF);

        exifPayload.CopyTo(
            result,
            6);

        Array.Copy(
            jpeg,
            2,
            result,
            6 + exifPayload.Length,
            jpeg.Length - 2);

        return result;
    }
}
