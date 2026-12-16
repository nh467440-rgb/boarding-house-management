using System.Security.Cryptography;
using System.Text.Json;

namespace BaiCuoiKy.Services.Ai;


public sealed class NativeDenseNetwork
{
    public int[] Layers { get; set; } = [];
    public double[][][] Weights { get; set; } = [];
    public double[][] Biases { get; set; } = [];

    public static NativeDenseNetwork Create(int[] layers, int seed)
    {
        if (layers.Length < 2 || layers.Any(size => size < 1))
            throw new ArgumentException("Network layers must contain at least input and output sizes.", nameof(layers));

        var random = new Random(seed);
        var network = new NativeDenseNetwork
        {
            Layers = layers,
            Weights = new double[layers.Length - 1][][],
            Biases = new double[layers.Length - 1][]
        };
        for (var layer = 0; layer < layers.Length - 1; layer++)
        {
            var limit = Math.Sqrt(6d / (layers[layer] + layers[layer + 1]));
            network.Weights[layer] = new double[layers[layer + 1]][ ];
            network.Biases[layer] = new double[layers[layer + 1]];
            for (var output = 0; output < layers[layer + 1]; output++)
            {
                network.Weights[layer][output] = new double[layers[layer]];
                for (var input = 0; input < layers[layer]; input++)
                    network.Weights[layer][output][input] = (random.NextDouble() * 2 - 1) * limit;
            }
        }
        return network;
    }

    public double[] Predict(double[] input)
    {
        Validate();
        if (input.Length != Layers[0]) throw new ArgumentException("Input size does not match network.", nameof(input));
        var activations = Forward(input);
        return activations[^1];
    }

    public double Train(double[][] inputs, double[][] targets, int epochs, double learningRate,
        int maxRows, CancellationToken cancellationToken = default)
    {
        Validate();
        if (inputs.Length != targets.Length || inputs.Length < 2)
            throw new ArgumentException("Training requires at least two paired input and target rows.");
        var sampleCount = Math.Min(inputs.Length, maxRows);
        var rowIds = sampleCount == inputs.Length
            ? Enumerable.Range(0, inputs.Length).ToArray()
            : Enumerable.Range(0, sampleCount)
                .Select(index => (int)((long)index * (inputs.Length - 1) / (sampleCount - 1)))
                .Distinct().ToArray();
        if (rowIds.Length < 2) throw new ArgumentException("Training sample limit is too small.", nameof(maxRows));
        var random = new Random(20261023 + inputs.Length + Layers[0]);
        var loss = double.PositiveInfinity;

        for (var epoch = 0; epoch < epochs; epoch++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Shuffle rows each epoch so recent database order cannot bias updates.
            for (var i = rowIds.Length - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (rowIds[i], rowIds[j]) = (rowIds[j], rowIds[i]);
            }

            loss = 0;
            foreach (var row in rowIds)
            {
                var input = inputs[row];
                var target = targets[row];
                if (input.Length != Layers[0] || target.Length != Layers[^1])
                    throw new ArgumentException("Training row size does not match network.");
                var activations = Forward(input);
                var deltas = new double[Layers.Length - 1][];
                var output = activations[^1];
                deltas[^1] = new double[output.Length];
                for (var i = 0; i < output.Length; i++)
                {
                    var difference = output[i] - target[i];
                    loss += difference * difference / output.Length;
                    deltas[^1][i] = Math.Clamp(2d * difference / output.Length, -2d, 2d);
                }

                for (var layer = Layers.Length - 3; layer >= 0; layer--)
                {
                    deltas[layer] = new double[Layers[layer + 1]];
                    for (var i = 0; i < deltas[layer].Length; i++)
                    {
                        var gradient = 0d;
                        for (var next = 0; next < deltas[layer + 1].Length; next++)
                            gradient += Weights[layer + 1][next][i] * deltas[layer + 1][next];
                        var activation = activations[layer + 1][i];
                        deltas[layer][i] = Math.Clamp(gradient * (1 - activation * activation), -2d, 2d);
                    }
                }

                for (var layer = 0; layer < Weights.Length; layer++)
                {
                    var previous = activations[layer];
                    for (var neuron = 0; neuron < Weights[layer].Length; neuron++)
                    {
                        var delta = deltas[layer][neuron];
                        Biases[layer][neuron] -= learningRate * delta;
                        for (var inputIndex = 0; inputIndex < previous.Length; inputIndex++)
                            Weights[layer][neuron][inputIndex] -= learningRate * delta * previous[inputIndex];
                    }
                }
            }
            loss /= rowIds.Length;
        }
        return loss;
    }

    public void Validate()
    {
        if (Layers.Length < 2 || Weights.Length != Layers.Length - 1 || Biases.Length != Weights.Length)
            throw new InvalidDataException("Stored AI model has an invalid network shape.");
        for (var layer = 0; layer < Weights.Length; layer++)
        {
            if (Weights[layer].Length != Layers[layer + 1] || Biases[layer].Length != Layers[layer + 1] ||
                Weights[layer].Any(row => row.Length != Layers[layer]))
                throw new InvalidDataException("Stored AI model weights do not match the declared network shape.");
        }
    }

    private double[][] Forward(double[] input)
    {
        var result = new double[Layers.Length][];
        result[0] = input;
        for (var layer = 0; layer < Weights.Length; layer++)
        {
            result[layer + 1] = new double[Layers[layer + 1]];
            for (var neuron = 0; neuron < result[layer + 1].Length; neuron++)
            {
                var value = Biases[layer][neuron];
                for (var i = 0; i < result[layer].Length; i++)
                    value += Weights[layer][neuron][i] * result[layer][i];
                result[layer + 1][neuron] = layer == Weights.Length - 1 ? value : Math.Tanh(value);
            }
        }
        return result;
    }
}

public sealed class NativeAiArtifact
{
    public string ModelName { get; set; } = "";
    public string ModelVersion { get; set; } = "";
    public DateTime TrainedAtUtc { get; set; }
    public int TrainingRows { get; set; }
    public double Threshold { get; set; }
    public double ValidationLoss { get; set; }
    public double[] Center { get; set; } = [];
    public double[] Scale { get; set; } = [];
    public double[] Residual90 { get; set; } = [];
    public double[] ForecastModelWeights { get; set; } = [];
    public NativeDenseNetwork Network { get; set; } = new();
    public Dictionary<string, object?> Metrics { get; set; } = new();
}

/// <summary>Stores ASP.NET trained weights under App_Data/AIModels, never in Python's .pt format.</summary>
public sealed class NativeAiModelStore(IWebHostEnvironment environment)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _directory = Path.Combine(environment.ContentRootPath, "App_Data", "AIModels");

    public async Task SaveAsync(string fileName, NativeAiArtifact artifact, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_directory);
        var path = Resolve(fileName);
        var tempPath = path + ".tmp";
        await File.WriteAllTextAsync(tempPath, JsonSerializer.Serialize(artifact, JsonOptions), cancellationToken);
        File.Move(tempPath, path, overwrite: true);
    }

    public async Task<NativeAiArtifact?> LoadAsync(string fileName, CancellationToken cancellationToken)
    {
        var path = Resolve(fileName);
        if (!File.Exists(path)) return null;
        await using var stream = File.OpenRead(path);
        var artifact = await JsonSerializer.DeserializeAsync<NativeAiArtifact>(stream, cancellationToken: cancellationToken);
        artifact?.Network.Validate();
        return artifact;
    }

    public string ArtifactUri(string fileName) => Resolve(fileName);

    public static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private string Resolve(string fileName)
    {
        if (Path.GetFileName(fileName) != fileName) throw new ArgumentException("Invalid AI model file name.", nameof(fileName));
        return Path.Combine(_directory, fileName);
    }
}
