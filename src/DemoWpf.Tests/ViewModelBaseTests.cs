using System.Collections.Generic;
using System.ComponentModel;
using DemoWpf.Core.Mvvm;
using FluentAssertions;
using Xunit;

namespace DemoWpf.Tests;

public class ViewModelBaseTests
{
    private sealed class FakeVm : ViewModelBase
    {
        private int _count;
        public int Count
        {
            get => _count;
            set => SetProperty(ref _count, value);
        }

        private string? _name;
        public string? Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }
    }

    [Fact]
    public void SetProperty_WhenValueChanges_UpdatesFieldAndRaisesEvent()
    {
        var vm = new FakeVm();
        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        vm.Count = 42;

        vm.Count.Should().Be(42);
        raised.Should().ContainSingle().Which.Should().Be(nameof(FakeVm.Count));
    }

    [Fact]
    public void SetProperty_WhenValueUnchanged_DoesNotRaiseEvent()
    {
        var vm = new FakeVm { Count = 7 };
        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        vm.Count = 7; // same value

        raised.Should().BeEmpty();
    }

    [Fact]
    public void SetProperty_WithReferenceType_UsesEqualityComparerDefault()
    {
        var vm = new FakeVm();
        var raised = 0;
        vm.PropertyChanged += (_, _) => raised++;

        vm.Name = "A";
        vm.Name = "A";          // unchanged → no event
        vm.Name = "B";          // changed   → event
        vm.Name = null;         // changed   → event
        vm.Name = null;         // unchanged → no event

        raised.Should().Be(3);
    }

    [Fact]
    public void SetProperty_MultipleProperties_EmitCorrectNames()
    {
        var vm = new FakeVm();
        var names = new List<string?>();
        vm.PropertyChanged += (_, e) => names.Add(e.PropertyName);

        vm.Count = 1;
        vm.Name  = "hello";

        names.Should().Equal(nameof(FakeVm.Count), nameof(FakeVm.Name));
    }
}
