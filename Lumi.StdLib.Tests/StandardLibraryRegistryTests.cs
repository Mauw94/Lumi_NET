namespace Lumi.StdLib.Tests;

[TestClass]
public sealed class StandardLibraryRegistryTests
{
    [TestMethod]
    public void PreludeGlobals_Contains_All_Prelude_Globals()
    {
        var globals = StandardLibraryRegistry.PreludeGlobals.ToDictionary(static g => g.Name);

        Assert.HasCount(7, globals);
        foreach (var name in new[] { StandardLibraryRegistry.FilePreludeName, StandardLibraryRegistry.MapPreludeName, StandardLibraryRegistry.MathPreludeName, StandardLibraryRegistry.SetPreludeName,
            StandardLibraryRegistry.AssertPreludeName, StandardLibraryRegistry.ClockPreludeName, StandardLibraryRegistry.ScriptPreludeName })
        {
            Assert.IsTrue(globals.ContainsKey(name), $"Missing prelude global {name}");
            Assert.AreEqual(StdLibTypeDescriptor.NativeObject(name), globals[name].Type);
        }
    }

    [TestMethod]
    public void TryGetStringMethod_Split_Takes_A_String_And_Returns_A_List()
    {
        var found = StandardLibraryRegistry.TryGetStringMethod(StdLibConstants.StringMethods.Split, out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.HasCount(1, descriptor.ParameterTypes);
        Assert.AreEqual(StdLibTypeDescriptor.String(), descriptor.ParameterTypes[0]);
        Assert.AreEqual(StdLibTypeDescriptor.Array(), descriptor.ReturnType);
    }

    [TestMethod]
    public void TryGetMapMethod_Has_Returns_Boolean()
    {
        var found = StandardLibraryRegistry.TryGetMapMethod(StdLibConstants.MapMethods.Has, out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.AreEqual(StdLibTypeDescriptor.Boolean(), descriptor.ReturnType);
    }

    [TestMethod]
    public void TryGetPreludeMethod_Map_Create_Returns_Map()
    {
        var found = StandardLibraryRegistry.TryGetPreludeMethod(StandardLibraryRegistry.MapPreludeName, StdLibConstants.MapPreludeMethods.Create, out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.AreEqual(StdLibTypeDescriptor.Map(), descriptor.ReturnType);
    }

    [TestMethod]
    public void TryGetPreludeGlobal_File_Returns_Descriptor()
    {
        var found = StandardLibraryRegistry.TryGetPreludeGlobal(StandardLibraryRegistry.FilePreludeName, out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.AreEqual(StandardLibraryRegistry.FilePreludeName, descriptor.Name);
        Assert.AreEqual(StdLibTypeDescriptor.NativeObject(StandardLibraryRegistry.FilePreludeName), descriptor.Type);
    }

    [TestMethod]
    public void TryGetPreludeGlobal_Unknown_Returns_False()
    {
        var found = StandardLibraryRegistry.TryGetPreludeGlobal("Missing", out var descriptor);

        Assert.IsFalse(found);
        Assert.IsNull(descriptor);
    }

    [TestMethod]
    public void TryGetPreludeMethod_ReadText_Returns_String_Signature()
    {
        var found = StandardLibraryRegistry.TryGetPreludeMethod(StandardLibraryRegistry.FilePreludeName, "readText", out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.HasCount(1, descriptor.ParameterTypes);
        Assert.AreEqual(StdLibTypeDescriptor.String(), descriptor.ParameterTypes[0]);
        Assert.AreEqual(StdLibTypeDescriptor.String(), descriptor.ReturnType);
    }

    [TestMethod]
    public void TryGetPreludeMethod_WriteText_Returns_Two_String_Parameters()
    {
        var found = StandardLibraryRegistry.TryGetPreludeMethod(StandardLibraryRegistry.FilePreludeName, "writeText", out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.HasCount(2, descriptor.ParameterTypes);
        Assert.AreEqual(StdLibTypeDescriptor.String(), descriptor.ParameterTypes[0]);
        Assert.AreEqual(StdLibTypeDescriptor.String(), descriptor.ParameterTypes[1]);
        Assert.AreEqual(StdLibTypeDescriptor.Undefined(), descriptor.ReturnType);
    }

    [TestMethod]
    public void TryGetPreludeMethod_UnknownMethod_Returns_False()
    {
        var found = StandardLibraryRegistry.TryGetPreludeMethod(StandardLibraryRegistry.FilePreludeName, "unknown", out var descriptor);

        Assert.IsFalse(found);
        Assert.IsNull(descriptor);
    }

    [TestMethod]
    public void TryGetArrayMethod_Length_Returns_Int_Signature()
    {
        var found = StandardLibraryRegistry.TryGetArrayMethod("length", out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.HasCount(0, descriptor.ParameterTypes);
        Assert.AreEqual(StdLibTypeDescriptor.Int(), descriptor.ReturnType);
    }

    [TestMethod]
    public void TryGetArrayMethod_Add_Returns_Array_Signature()
    {
        var found = StandardLibraryRegistry.TryGetArrayMethod("add", out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.HasCount(1, descriptor.ParameterTypes);
        Assert.AreEqual(StdLibTypeDescriptor.Unknown(), descriptor.ParameterTypes[0]);
        Assert.AreEqual(StdLibTypeDescriptor.Array(), descriptor.ReturnType);
    }

    [TestMethod]
    public void TryGetPreludeMethod_WriteLines_Returns_Array_Signature()
    {
        var found = StandardLibraryRegistry.TryGetPreludeMethod(StandardLibraryRegistry.FilePreludeName, "writeLines", out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.HasCount(2, descriptor.ParameterTypes);
        Assert.AreEqual(StdLibTypeDescriptor.String(), descriptor.ParameterTypes[0]);
        Assert.AreEqual(StdLibTypeDescriptor.Array(), descriptor.ParameterTypes[1]);
        Assert.AreEqual(StdLibTypeDescriptor.Undefined(), descriptor.ReturnType);
    }

    [TestMethod]
    public void TryGetArrayMethod_UnknownMethod_Returns_False()
    {
        var found = StandardLibraryRegistry.TryGetArrayMethod("map", out var descriptor);

        Assert.IsFalse(found);
        Assert.IsNull(descriptor);
    }

    [TestMethod]
    public void TrGetPreludeMethod_ReadLines_Returns_Array_Signature()
    {
        var found = StandardLibraryRegistry.TryGetPreludeMethod(StandardLibraryRegistry.FilePreludeName, "readLines", out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.HasCount(1, descriptor.ParameterTypes);
        Assert.AreEqual(StdLibTypeDescriptor.String(), descriptor.ParameterTypes[0]);
        Assert.AreEqual(StdLibTypeDescriptor.Array(), descriptor.ReturnType);
    }

    [TestMethod]
    public void TrGetPreludeMethod_AppendText_Returns_Two_String_Parameters()
    {
        var found = StandardLibraryRegistry.TryGetPreludeMethod(StandardLibraryRegistry.FilePreludeName, "appendText", out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.HasCount(2, descriptor.ParameterTypes);
        Assert.AreEqual(StdLibTypeDescriptor.String(), descriptor.ParameterTypes[0]);
        Assert.AreEqual(StdLibTypeDescriptor.String(), descriptor.ParameterTypes[1]);
        Assert.AreEqual(StdLibTypeDescriptor.Undefined(), descriptor.ReturnType);
    }

    [TestMethod]
    public void TrGetPreludeMethod_Create()
    {
        var found = StandardLibraryRegistry.TryGetPreludeMethod(StandardLibraryRegistry.FilePreludeName, "create", out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.HasCount(1, descriptor.ParameterTypes);
        Assert.AreEqual(StdLibTypeDescriptor.String(), descriptor.ParameterTypes[0]);
        Assert.AreEqual(StdLibTypeDescriptor.Undefined(), descriptor.ReturnType);
    }

    [TestMethod]
    public void TrGetPreludeMethod_Delete()
    {
        var found = StandardLibraryRegistry.TryGetPreludeMethod(StandardLibraryRegistry.FilePreludeName, "delete", out var descriptor);

        Assert.IsTrue(found);
        Assert.IsNotNull(descriptor);
        Assert.HasCount(1, descriptor.ParameterTypes);
        Assert.AreEqual(StdLibTypeDescriptor.String(), descriptor.ParameterTypes[0]);
        Assert.AreEqual(StdLibTypeDescriptor.Undefined(), descriptor.ReturnType);
    }
}
