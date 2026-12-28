using System.Drawing;
using KerkenezNews.Models;
using Xunit;

namespace KerkenezNews.Tests
{
    public sealed class WindowScalingTests
    {
        private static readonly Rectangle StandardWorkArea = new Rectangle(0, 0, 1920, 1040);

        [Theory]
        [InlineData(0.60, 0.56, 1152, 582, 384, 229)]
        [InlineData(0.50, 0.50, 960, 520, 480, 260)]
        [InlineData(0.75, 0.70, 1440, 728, 240, 156)]
        [InlineData(1.00, 1.00, 1920, 1040, 0, 0)]
        public void CalculateWindowBounds_PresetsCenterCorrectlyOnStandardScreen(
            double widthScale,
            double heightScale,
            int expectedWidth,
            int expectedHeight,
            int expectedLeft,
            int expectedTop)
        {
            var bounds = AppSettings.CalculateWindowBounds(StandardWorkArea, widthScale, heightScale);

            Assert.Equal(expectedWidth, bounds.Width);
            Assert.Equal(expectedHeight, bounds.Height);
            Assert.Equal(expectedLeft, bounds.Left);
            Assert.Equal(expectedTop, bounds.Top);
        }

        [Fact]
        public void CalculateWindowBounds_ClampsSmallPercentagesToMinimumSize()
        {
            var bounds = AppSettings.CalculateWindowBounds(StandardWorkArea, 0.20, 0.20);

            Assert.Equal(AppSettings.MinWindowWidth, bounds.Width);
            Assert.Equal(AppSettings.MinWindowHeight, bounds.Height);
            Assert.Equal((StandardWorkArea.Width - AppSettings.MinWindowWidth) / 2, bounds.Left);
            Assert.Equal((StandardWorkArea.Height - AppSettings.MinWindowHeight) / 2, bounds.Top);
        }

        [Fact]
        public void CalculateWindowBounds_ClampsSafelyOnScreenSmallerThanMinimum()
        {
            var tinyArea = new Rectangle(0, 0, 500, 320);

            var bounds = AppSettings.CalculateWindowBounds(tinyArea, 0.50, 0.50);

            Assert.Equal(500, bounds.Width);
            Assert.Equal(320, bounds.Height);
            Assert.Equal(0, bounds.Left);
            Assert.Equal(0, bounds.Top);
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(-0.5)]
        [InlineData(1.5)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void NormalizeWindowScale_InvalidValuesFallBackToDefault(double invalidScale)
        {
            Assert.Equal(
                AppSettings.DefaultWindowWidthScale,
                AppSettings.NormalizeWindowScale(invalidScale, AppSettings.DefaultWindowWidthScale));
            Assert.Equal(
                AppSettings.DefaultWindowHeightScale,
                AppSettings.NormalizeWindowScale(invalidScale, AppSettings.DefaultWindowHeightScale));
        }

        [Fact]
        public void CalculateWindowBounds_CentersOnSecondaryMonitorWithNegativeLeft()
        {
            var secondaryLeftArea = new Rectangle(-1920, 100, 1920, 1040);

            var bounds = AppSettings.CalculateWindowBounds(secondaryLeftArea, 0.50, 0.50);

            Assert.Equal(960, bounds.Width);
            Assert.Equal(520, bounds.Height);
            Assert.Equal(-1440, bounds.Left);
            Assert.Equal(360, bounds.Top);
        }
    }
}
