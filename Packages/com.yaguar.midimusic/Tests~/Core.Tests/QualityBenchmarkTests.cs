using Xunit;
using Xunit.Abstractions;

namespace Yaguar.MidiMusic.Core.Tests
{
    public class QualityBenchmarkTests : IClassFixture<SoundFontFixture>
    {
        readonly SoundFontFixture fx;
        readonly ITestOutputHelper output;

        public QualityBenchmarkTests(SoundFontFixture fixture, ITestOutputHelper output)
        {
            fx = fixture;
            this.output = output;
        }

        [Fact]
        public void Measures_a_plausible_load()
        {
            float withFx = QualityBenchmark.Measure(fx.SoundFont, 48000, 64, true);
            float withoutFx = QualityBenchmark.Measure(fx.SoundFont, 48000, 64, false);
            float half = QualityBenchmark.Measure(fx.SoundFont, 24000, 64, true);
            output.WriteLine($"PC: con efectos {withFx:P2}, sin efectos {withoutFx:P2}, a 24 kHz {half:P2}");

            Assert.InRange(withFx, 0.0001f, 0.5f);   // en una PC tiene que ser bajo
            Assert.True(half < withFx, "a media frecuencia tiene que costar menos");
        }
    }
}
