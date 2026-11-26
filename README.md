# Práctica 1: Configuración del Entorno y Hola Mundo Multihilo en C#

Aplicación de consola en C# (.NET 10) que determina la cantidad de procesadores lógicos del equipo con `Environment.ProcessorCount` y lanza tareas en paralelo controlando de forma explícita el grado máximo de paralelismo (`MaxDegreeOfParallelism`).

## Contenido

El programa compara tres estrategias de ejecución sobre la misma carga de trabajo:

1. **Secuencial:** bucle `for` tradicional en el hilo principal.
2. **`Parallel.For`:** con `ParallelOptions.MaxDegreeOfParallelism = Environment.ProcessorCount`.
3. **`Task.Run` + `Task.WhenAll`:** limitado con un `SemaphoreSlim` inicializado con `Environment.ProcessorCount`.

Cada fase mide su tiempo con `Stopwatch` y al final se muestra una tabla con el tiempo, el speedup, la concurrencia máxima observada y la cantidad de hilos utilizados.

El grado de paralelismo solo limita cuántas tareas se ejecutan a la vez; el planificador de la Task Parallel Library (TPL) decide qué hilo del ThreadPool ejecuta cada tarea, sin forzar un mapeo estático de un hilo por núcleo.

## Requisitos

- .NET SDK 10.0
- Visual Studio 2026 (o `dotnet` CLI)

## Ejecución

Desde Visual Studio: abrir `HolaMundoMultihilo.slnx` y ejecutar con `Ctrl+F5`.

Desde la terminal:

```bash
dotnet run --project HolaMundoMultihilo
```

---

# Práctica de Laboratorio 1: Ley de Amdahl y Análisis de Rendimiento Concurrente

Carpeta: [`LeyAmdahlPedidos`](LeyAmdahlPedidos/ProcesamientoPedidos.cs)

Procesamiento de 30,000 pedidos de comercio electrónico, cada uno con un cálculo matemático intensivo, comparando la versión secuencial con versiones paralelas:

1. **Secuencial:** bucle `for` original.
2. **`Parallel.For` sin `lock`:** incorrecta a propósito, para demostrar la condición de carrera sobre la variable compartida `total`.
3. **`Parallel.For` con `lock` en cada pedido:** probada con `MaxDegreeOfParallelism` de 1, 2, 4, 8 y 16.
4. **`Parallel.For` con acumuladores locales:** `localInit` / `localFinally`, con un solo `lock` por hilo.

Para cada grado de paralelismo se calcula el Speedup `S = T_secuencial / T_paralelo` y la Eficiencia `E = S / p`. El análisis (Ley de Amdahl, Ley de Gustafson y la pregunta general) está al final del archivo, en el comentario `/* Mi análisis ... */`.

```bash
dotnet run -c Release --project LeyAmdahlPedidos
```

---

# Práctica de Laboratorio 2: Ley de Gustafson y Análisis de Rendimiento Concurrente

Carpeta: [`LeyGustafsonPedidos`](LeyGustafsonPedidos/LeyGustafsonPedidos.cs)

En lugar de terminar el mismo trabajo más rápido, se busca procesar más pedidos dentro de la misma ventana de tiempo:

1. Se mide la referencia: 100,000 pedidos con grado de paralelismo 1.
2. Para los grados 2, 4, 8 y 16 se prueba la hipótesis ideal (100,000 × p) y se ajusta la cantidad de pedidos hasta que el tiempo quede dentro de la referencia ±10 %.
3. Se calcula el factor de capacidad `C = N_p / N_1`, el throughput (pedidos por segundo) y se compara con el modelo de Gustafson `S = p - f (p - 1)` con `f = 5 %`.

El análisis está al final del archivo, en el comentario `/* Mi análisis ... */`.

```bash
dotnet run -c Release --project LeyGustafsonPedidos
```

---

# Práctica de Laboratorio 3: Descomposición de Tareas, Grafos de Dependencia y Mapeo

Carpeta: [`DescomposicionMinimo`](DescomposicionMinimo/DescomposicionMinimo.cs)

Búsqueda concurrente del valor mínimo en un arreglo de 50,000,000 de enteros aleatorios (semilla fija):

1. **Secuencial:** recorrido de referencia.
2. **Enfoque A (descomposición de datos):** `Environment.ProcessorCount` particiones estáticas, una `Task` por partición y reducción secuencial de los mínimos locales.
3. **Enfoque B (descomposición recursiva):** divide y vencerás con `Task.Run` y un umbral de granularidad; se prueba con 1,000, 10,000, 1,000,000 y 10,000,000 elementos y se cuenta cuántas tareas se crean.

Cada versión se mide con `Stopwatch` (calentamiento + mediana de 7 ejecuciones) y se valida contra el mínimo secuencial. El grafo de dependencias de Quicksort y el análisis de la sobre-descomposición y del ThreadPool están en el reporte PDF de la práctica.

```bash
dotnet run -c Release --project DescomposicionMinimo
```

---

# Práctica de Laboratorio 4: Transposición de Matrices Paralela y Localidad de Caché

Carpeta: [`TransposicionMatrices`](TransposicionMatrices/TransposicionMatrices.cs)

Transposición de matrices `double` aleatorias de 1024 × 1024, 2000 × 2000 y 2048 × 2048:

1. **Secuencial ingenua** (i-j).
2. **Reordenamiento de bucles:** 2a. bucles intercambiados (j-i) y 2b. recorrido por bloques de 32 × 32 (loop tiling).
3. **Paralela con `Parallel.For`:** 3a. por filas y 3b. por franjas de bloques.

Se reporta el tiempo (mediana de 11 ejecuciones), el speedup frente a la versión ingenua y frente a la mejor secuencial, y se valida cada versión con `|resultado[i,j] - referencia[i,j]| < 1e-7`.

```bash
dotnet run -c Release --project TransposicionMatrices
```

---

# Práctica de Laboratorio 5: Reducción Paralela, Contención de Hilos y Estado Local

Carpeta: [`ReduccionParalela`](ReduccionParalela/ReduccionParalela.cs)

Suma de arreglos de 1,000,000, 5,000,000 y 10,000,000 de valores `double` uniformes en [-1, 1):

1. **Secuencial simple.**
2. **`Parallel.For` con `lock` masivo:** cada iteración toma el candado para sumar en la variable compartida.
3. **`Parallel.For` con estado local:** `localInit` / `body` / `localFinally`; el `lock` solo se toma una vez por tarea.
4. **3b. Estado local por bloques:** la misma estructura, con un `for` interno por bloque para reducir el costo de invocar el delegado.

Se mide el tiempo (mediana), la cantidad de locks y `Monitor.LockContentionCount`, y se valida `|suma_paralela - suma_secuencial| < 1e-8`. Un experimento extra con valores en [0, 1000) compara la tolerancia absoluta con la relativa y con la suma compensada de Neumaier.

```bash
dotnet run -c Release --project ReduccionParalela
```

---

# Asignación Teórica 6 (experimento): Algoritmos de Prefijo (Scan)

Carpeta: [`ScanParalelo`](ScanParalelo/ScanParalelo.cs)

Scan inclusivo de 2^20 y 2^24 enteros `long` con cuatro algoritmos: secuencial, Hillis-Steele, Blelloch (up-sweep / down-sweep) y por bloques en tres fases con 1, 2, 4, 6, 8 y 12 hilos. Cada resultado se compara con el secuencial y se reporta el trabajo (número de sumas) y las fases sincronizadas de cada algoritmo.

```bash
dotnet run -c Release --project ScanParalelo
```

---

# Práctica de Laboratorio 6: Multiplicación de Matrices Paralela por Bloques

Carpeta: [`MultiplicacionMatrices`](MultiplicacionMatrices/MultiplicacionMatrices.cs)

C = A x B con matrices `double` de 1024 x 1024 (o 2048 x 2048 pasando el tamaño como argumento):

1. **Secuencial clásica** (i-j-k).
2. **Paralela clásica:** `Parallel.For` sobre las filas de C.
3. **Paralela por bloques** B = 64 y B = 128: `Parallel.For` reparte los bloques de C; los bloques internos se recorren en secuencia para que quepan en la caché.

Además se mide el algoritmo por bloques con un solo hilo para separar el efecto de la caché del efecto del paralelismo. Cada versión se valida contra la secuencial con tolerancia 1e-9.

```bash
dotnet run -c Release --project MultiplicacionMatrices
dotnet run -c Release --project MultiplicacionMatrices -- 2048
```
