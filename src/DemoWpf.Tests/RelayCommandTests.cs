using System;
using DemoWpf.Core.Mvvm;
using FluentAssertions;
using Xunit;

namespace DemoWpf.Tests;

public class RelayCommandTests
{
    [Fact]
    public void Execute_NoParam_InvokesAction()
    {
        var hits = 0;
        var cmd = new RelayCommand(() => hits++);

        cmd.Execute(null);

        hits.Should().Be(1);
    }

    [Fact]
    public void Execute_WithParam_ReceivesParameter()
    {
        object? seen = null;
        var cmd = new RelayCommand(p => seen = p);

        cmd.Execute("hello");

        seen.Should().Be("hello");
    }

    [Fact]
    public void CanExecute_WithoutPredicate_ReturnsTrue()
    {
        var cmd = new RelayCommand(() => { });

        cmd.CanExecute(null).Should().BeTrue();
        cmd.CanExecute(123).Should().BeTrue();
    }

    [Fact]
    public void CanExecute_WithPredicate_ReturnsPredicateResult()
    {
        var cmd = new RelayCommand(() => { }, () => false);

        cmd.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public void CanExecute_WithParameterPredicate_UsesParameter()
    {
        var cmd = new RelayCommand(_ => { }, p => (int)p! > 10);

        cmd.CanExecute(5).Should().BeFalse();
        cmd.CanExecute(11).Should().BeTrue();
    }

    [Fact]
    public void Ctor_NullParameterizedAction_Throws()
    {
        // Chỉ overload Action<object?> validate; overload Action không (delegates qua lambda non-null).
        Action act = () => new RelayCommand((Action<object?>)null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("execute");
    }
}
