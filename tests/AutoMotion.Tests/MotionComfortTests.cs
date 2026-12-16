using AutoMotion.Models;
using Xunit;

namespace AutoMotion.Tests;

public class MotionComfortTests
{
    [Fact]
    public void Damp_KisarYalnizcaAyarAcikken()
    {
        Assert.Equal(10, MotionComfort.Damp(10, false));
        Assert.Equal(10 * MotionComfort.ReducedFactor, MotionComfort.Damp(10, true), 6);
    }
}
