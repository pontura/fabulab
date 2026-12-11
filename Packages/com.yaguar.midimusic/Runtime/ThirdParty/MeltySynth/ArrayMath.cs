#nullable enable
using Unity.IL2CPP.CompilerServices;

namespace MeltySynth
{
    // MODIFICADO para Unity/IL2CPP (Yaguar): el original usaba System.Numerics.Vector<float> con
    // MemoryMarshal.Cast. Con el JIT de .NET es SIMD real, pero en IL2CPP (sobre todo con
    // "Faster (smaller) builds") termina en código genérico compartido muy lento, y este es el
    // camino más caliente del sintetizador (una llamada por voz y por bloque). Los bucles escalares
    // simples los vectoriza el compilador de C++ (NEON) sin overhead de genéricos.
    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    internal static class ArrayMath
    {
        public static void MultiplyAdd(float a, float[] x, float[] destination)
        {
            int n = destination.Length;
            int i = 0;
            for (; i <= n - 4; i += 4)
            {
                destination[i] += a * x[i];
                destination[i + 1] += a * x[i + 1];
                destination[i + 2] += a * x[i + 2];
                destination[i + 3] += a * x[i + 3];
            }
            for (; i < n; i++)
            {
                destination[i] += a * x[i];
            }
        }

        public static void MultiplyAdd(float a, float step, float[] x, float[] destination)
        {
            for (var i = 0; i < destination.Length; i++)
            {
                destination[i] += a * x[i];
                a += step;
            }
        }
    }
}
