// Agregado para Unity (Yaguar). IL2CPP reconoce este atributo por nombre completo y permite
// desactivar los chequeos de null y de límites de arrays en las clases del camino de audio.
// Ver: https://docs.unity3d.com/Manual/scripting-backends-il2cpp.html (Il2CppSetOption)
using System;

namespace Unity.IL2CPP.CompilerServices
{
    internal enum Option
    {
        NullChecks = 1,
        ArrayBoundsChecks = 2,
        DivideByZeroChecks = 3
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Property, Inherited = false, AllowMultiple = true)]
    internal sealed class Il2CppSetOptionAttribute : Attribute
    {
        public Option Option { get; }
        public object Value { get; }

        public Il2CppSetOptionAttribute(Option option, object value)
        {
            Option = option;
            Value = value;
        }
    }
}
