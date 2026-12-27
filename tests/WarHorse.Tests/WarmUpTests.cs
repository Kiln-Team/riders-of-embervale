// SPDX-License-Identifier: MIT
using System.Reflection;
using Xunit;

namespace WarHorse.Tests;

public sealed class WarmUpTests
{
    /// <summary>A type of another assembly that isn't there: .NET says so when it is asked for the type's fields or methods.</summary>
    private sealed class Broken(bool fields) : TypeDelegator(typeof(Version))
    {
        public override FieldInfo[] GetFields(BindingFlags bindingAttr) => fields ? throw new FileNotFoundException("no such assembly") : [];
        public override MethodInfo[] GetMethods(BindingFlags bindingAttr) => throw new TypeLoadException("no such type");
    }

    /// <summary>It runs on a thread of its own, and what nobody catches there ends the whole game.</summary>
    [Theory]
    [InlineData(true), InlineData(false)]
    public void ATypeThatCannotBeReadIsPassedOver(bool fields) => Assert.Equal(0, WarmUp.Compile(new Broken(fields), []));

    [Fact]
    public void ATypesMethodsAreCompiled() => Assert.True(WarmUp.Compile(typeof(DownWay), []) > 5);

    /// <summary>Only what she really goes through is compiled then: so most of those landings have to come to an end.</summary>
    [Fact]
    public void TheDragonLandsBeforehandOnLandThatIsMadeUp() => Assert.InRange(OwnWarmUp.Fly(static () => false), 6, 10);

    [Fact]
    public void AndNotAnyMoreOnceTheModGoes() => Assert.Equal(0, OwnWarmUp.Fly(static () => true));
}
