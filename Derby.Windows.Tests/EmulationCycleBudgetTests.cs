using Xunit;

namespace Derby.Tests;

public sealed class EmulationCycleBudgetTests
{
    [Theory]
    [InlineData(100)]
    [InlineData(144)]
    public void WholeInstructionOverrunsDoNotAccumulateAtEitherHostCadence(int hostRate)
    {
        const int instructionTStates = 11;
        const int seconds = 5;
        var budget = new EmulationCycleBudget();
        long executed = 0;
        for (int i = 0; i < seconds * hostRate; i++)
        {
            int due = budget.Accrue((double)SpectrumMachine.CpuClockHz48 / hostRate,
                2 * SpectrumMachine.FrameTStates48);
            if (due == 0)
                continue;
            int actual = (due + instructionTStates - 1) / instructionTStates * instructionTStates;
            budget.Consume(actual);
            executed += actual;
        }

        long ideal = (long)seconds * SpectrumMachine.CpuClockHz48;
        Assert.InRange(executed, ideal - instructionTStates + 1, ideal + instructionTStates - 1);
    }

    [Fact]
    public void OverrunAndFractionAreCarriedUntilSchedulerReset()
    {
        var budget = new EmulationCycleBudget();
        Assert.Equal(3, budget.Accrue(3.5, 50));
        budget.Consume(4);
        Assert.Equal(0, budget.Accrue(0.25, 50));
        Assert.Equal(1, budget.Accrue(1.25, 50));
        budget.Consume(4);
        budget.Reset();
        Assert.Equal(3, budget.Accrue(3.5, 50));
    }

    [Fact]
    public void DelayedTicksStillHaveABoundedCatchUpBudget()
    {
        var budget = new EmulationCycleBudget();
        Assert.Equal(50, budget.Accrue(300, 50));
        budget.Consume(52);
        Assert.Equal(48, budget.Accrue(50, 50));
    }
}
