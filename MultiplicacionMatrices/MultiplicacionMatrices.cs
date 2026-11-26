/*
 * ==================================================================
 *   Instituto Tecnológico de Las Américas (ITLA)
 *   Programación Paralela
 *
 *   Práctica de Laboratorio 6
 *   Multiplicación de Matrices Paralela por Bloques y Localidad de Caché
 *
 *   Estudiante : Brian Amaury Guzman Mañon
 *   Matrícula  : 2024-1286
 *   Docente    : Erick Leonardo Perez Veloz
 *   Fecha      : 25 de noviembre de 2026
 *   Repositorio: https://github.com/Printbriandev/Practica-1-p-paralela
 *
 *   Equipo de pruebas:
 *     CPU   : AMD Ryzen 5 7535HS (6 núcleos físicos, 12 lógicos)
 *     SO    : Windows 11 Home, conectado a la corriente
 *     .NET  : SDK 10.0.401, compilado en modo Release
 *
 *   Ejecución:  dotnet run -c Release            (n = 1024)
 *               dotnet run -c Release -- 2048    (n = 2048)
 * ==================================================================
 */

using System;
using System.Diagnostics;
using System.Threading.Tasks;

class Program
{
    // Tamaños de bloque que pide la práctica
    static readonly int[] Bloques = { 64, 128 };

    // Repeticiones de las versiones paralelas (se reporta la mediana)
    const int Repeticiones = 3;

    // Diferencia máxima aceptada frente a la versión secuencial
    const double Tolerancia = 1e-9;

    static void Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        int n = args.Length > 0 ? int.Parse(args[0]) : 1024;
        int p = Environment.ProcessorCount;

        Console.WriteLine($" Lab 6: multiplicación de matrices C = A x B de {n} x {n} doubles ({n * (long)n * 8 / (1024 * 1024)} MB por matriz)");
        Console.WriteLine($" Procesadores lógicos: {p}   Secuencial: 1 ejecución   Paralelas: mediana de {Repeticiones}   Tolerancia: {Tolerancia:0E+0}");

        double[,] A = GenerarMatriz(n, 1);
        double[,] B = GenerarMatriz(n, 2);

        // Calentamiento del compilador JIT con matrices pequeñas
        var a0 = GenerarMatriz(64, 3); var b0 = GenerarMatriz(64, 4);
        MultiplicarSecuencial(a0, b0); MultiplicarParalelaClasica(a0, b0); MultiplicarPorBloques(a0, b0, 32);

        double[,] referencia = null!;
        var reloj = Stopwatch.StartNew();
        referencia = MultiplicarSecuencial(A, B);
        reloj.Stop();
        double tSec = reloj.Elapsed.TotalMilliseconds;

        Console.WriteLine();
        Console.WriteLine("   Versión                                  Tiempo (ms)   Speedup   Eficiencia   Dif. máx. vs. secuencial");
        Console.WriteLine(" ----------------------------------------------------------------------------------------------------");
        Imprimir("1. Secuencial clásica (i-j-k)", tSec, tSec, 1, "(referencia)");

        double[,] c = null!;
        double tPar = Medir(() => c = MultiplicarParalelaClasica(A, B));
        Imprimir("2. Paralela clásica (Parallel.For en i)", tPar, tSec, p, Validar(referencia, c, n));

        foreach (int b in Bloques)
        {
            double tBloque = Medir(() => c = MultiplicarPorBloques(A, B, b));
            Imprimir($"3. Paralela por bloques B = {b}", tBloque, tSec, p, Validar(referencia, c, n));
        }

        // Referencia extra: el algoritmo por bloques con un solo hilo, para separar el efecto de la caché
        // del efecto del paralelismo (no forma parte de las tres versiones pedidas)
        reloj.Restart();
        c = MultiplicarPorBloques(A, B, Bloques[0], 1);
        reloj.Stop();
        Imprimir($"   Extra: bloques B = {Bloques[0]} con 1 solo hilo", reloj.Elapsed.TotalMilliseconds, tSec, 1, Validar(referencia, c, n));
        Console.WriteLine(" ----------------------------------------------------------------------------------------------------");
        Console.WriteLine($"   Speedup = T_secuencial / T_version     Eficiencia = Speedup / {p}");
    }

    // Matriz n x n con valores aleatorios en [0, 1) y semilla fija
    static double[,] GenerarMatriz(int n, int semilla)
    {
        var aleatorio = new Random(semilla);
        var m = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                m[i, j] = aleatorio.NextDouble();
        return m;
    }

    // 1. Secuencial clásica: triple for i-j-k. B[k, j] se recorre por columnas (salto de n * 8 bytes)
    static double[,] MultiplicarSecuencial(double[,] A, double[,] B)
    {
        int n = A.GetLength(0);
        var C = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                double suma = 0.0;
                for (int k = 0; k < n; k++)
                    suma += A[i, k] * B[k, j];
                C[i, j] = suma;
            }
        return C;
    }

    // 2. Paralela clásica: el mismo algoritmo, con el bucle externo (filas de C) repartido por Parallel.For.
    //    Cada iteración escribe solo su fila i de C, así que no hay condiciones de carrera.
    static double[,] MultiplicarParalelaClasica(double[,] A, double[,] B)
    {
        int n = A.GetLength(0);
        var C = new double[n, n];
        Parallel.For(0, n, i =>
        {
            for (int j = 0; j < n; j++)
            {
                double suma = 0.0;
                for (int k = 0; k < n; k++)
                    suma += A[i, k] * B[k, j];
                C[i, j] = suma;
            }
        });
        return C;
    }

    // 3. Paralela por bloques: C se divide en bloques de b x b. Parallel.For reparte los bloques de C
    //    (bloques externos) entre las tareas; cada tarea es dueña exclusiva de su bloque de C y lo
    //    calcula recorriendo los bloques de A y B de forma secuencial, de modo que los tres bloques
    //    que usa a la vez permanecen en la caché del núcleo mientras se reutilizan.
    static double[,] MultiplicarPorBloques(double[,] A, double[,] B, int b, int hilos = -1)
    {
        int n = A.GetLength(0);
        var C = new double[n, n];
        int bloquesPorLado = (n + b - 1) / b;

        var opciones = new ParallelOptions { MaxDegreeOfParallelism = hilos };
        Parallel.For(0, bloquesPorLado * bloquesPorLado, opciones, indice =>
        {
            int ii = (indice / bloquesPorLado) * b;     // primera fila del bloque de C
            int jj = (indice % bloquesPorLado) * b;     // primera columna del bloque de C
            int finI = Math.Min(ii + b, n);
            int finJ = Math.Min(jj + b, n);

            for (int kk = 0; kk < n; kk += b)           // bloques internos, en secuencia
            {
                int finK = Math.Min(kk + b, n);
                for (int i = ii; i < finI; i++)
                    for (int k = kk; k < finK; k++)
                    {
                        double aik = A[i, k];           // se reutiliza en toda la fila del bloque
                        for (int j = jj; j < finJ; j++)
                            C[i, j] += aik * B[k, j];   // B y C se recorren por filas (contiguo)
                    }
            }
        });
        return C;
    }

    // Diferencia máxima |C[i,j] - referencia[i,j]| y si cumple la tolerancia
    static string Validar(double[,] referencia, double[,] C, int n)
    {
        double maxDif = 0;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                maxDif = Math.Max(maxDif, Math.Abs(C[i, j] - referencia[i, j]));
        return $"{maxDif:0.00E+00} {(maxDif < Tolerancia ? "OK" : "ERROR")}";
    }

    static void Imprimir(string nombre, double t, double tSec, int p, string validacion)
    {
        double s = tSec / t;
        Console.WriteLine($"   {nombre,-40} {t,11:F1}   {s,6:F2}x   {s / p,10:F3}   {validacion}");
    }

    // Mediana de Repeticiones ejecuciones en ms (el JIT ya se calentó en Main)
    static double Medir(Action accion)
    {
        var tiempos = new double[Repeticiones];
        for (int r = 0; r < Repeticiones; r++)
        {
            var reloj = Stopwatch.StartNew();
            accion();
            reloj.Stop();
            tiempos[r] = reloj.Elapsed.TotalMilliseconds;
        }
        Array.Sort(tiempos);
        return tiempos[Repeticiones / 2];
    }
}
