namespace BaiCuoiKy.Services;

/// <summary>A small online-trained, multi-layer autoencoder for login behavior.</summary>
public sealed class DeepBehaviorModel
{
    private const int InputSize = 5;
    private const int HiddenSize = 8;
    private const int LatentSize = 3;
    private const float LearningRate = 0.004f;
    private readonly object _gate = new();
    private readonly float[,] _w1 = new float[HiddenSize, InputSize];
    private readonly float[] _b1 = new float[HiddenSize];
    private readonly float[,] _w2 = new float[LatentSize, HiddenSize];
    private readonly float[] _b2 = new float[LatentSize];
    private readonly float[,] _w3 = new float[HiddenSize, LatentSize];
    private readonly float[] _b3 = new float[HiddenSize];
    private readonly float[,] _w4 = new float[InputSize, HiddenSize];
    private readonly float[] _b4 = new float[InputSize];
    private int _trainedSamples;

    public DeepBehaviorModel()
    {
        var random = new Random(20261023);
        Init(_w1, random, 0.45f); Init(_w2, random, 0.5f);
        Init(_w3, random, 0.5f); Init(_w4, random, 0.45f);
    }

    public int TrainedSamples { get { lock (_gate) return _trainedSamples; } }
    public bool IsReady => TrainedSamples >= 20;

    public void WarmUp(IEnumerable<float[]> normalSamples)
    {
        lock (_gate)
        {
            if (_trainedSamples > 0) return;
            foreach (var sample in normalSamples)
            {
                if (sample.Length != InputSize) continue;
                for (var i = 0; i < 4; i++) TrainOne(sample);
                _trainedSamples++;
            }
        }
    }

    public float? Score(float[] input)
    {
        lock (_gate)
        {
            if (_trainedSamples < 20) return null;
            var output = Forward(input, out _, out _, out _);
            var error = 0f;
            for (var i = 0; i < InputSize; i++) error += (output[i] - input[i]) * (output[i] - input[i]);
            return error / InputSize;
        }
    }

    public void LearnNormal(float[] input)
    {
        lock (_gate)
        {
            for (var i = 0; i < 4; i++) TrainOne(input);
            _trainedSamples++;
        }
    }

    private float[] Forward(float[] x, out float[] h1, out float[] z, out float[] h2)
    {
        h1 = new float[HiddenSize]; z = new float[LatentSize]; h2 = new float[HiddenSize];
        for (var i = 0; i < HiddenSize; i++) h1[i] = Relu(_b1[i] + Dot(_w1, i, x));
        for (var i = 0; i < LatentSize; i++) z[i] = Relu(_b2[i] + Dot(_w2, i, h1));
        for (var i = 0; i < HiddenSize; i++) h2[i] = Relu(_b3[i] + Dot(_w3, i, z));
        var output = new float[InputSize];
        for (var i = 0; i < InputSize; i++) output[i] = Sigmoid(_b4[i] + Dot(_w4, i, h2));
        return output;
    }

    private void TrainOne(float[] x)
    {
        var output = Forward(x, out var h1, out var z, out var h2);
        var d4 = new float[InputSize];
        for (var i = 0; i < InputSize; i++) d4[i] = (output[i] - x[i]) * output[i] * (1 - output[i]);
        var d3 = new float[HiddenSize];
        for (var j = 0; j < HiddenSize; j++)
        {
            for (var i = 0; i < InputSize; i++) d3[j] += _w4[i, j] * d4[i];
            d3[j] *= h2[j] > 0 ? 1 : 0;
        }
        var d2 = new float[LatentSize];
        for (var j = 0; j < LatentSize; j++)
        {
            for (var i = 0; i < HiddenSize; i++) d2[j] += _w3[i, j] * d3[i];
            d2[j] *= z[j] > 0 ? 1 : 0;
        }
        var d1 = new float[HiddenSize];
        for (var j = 0; j < HiddenSize; j++)
        {
            for (var i = 0; i < LatentSize; i++) d1[j] += _w2[i, j] * d2[i];
            d1[j] *= h1[j] > 0 ? 1 : 0;
        }

        Update(_w4, _b4, d4, h2); Update(_w3, _b3, d3, z);
        Update(_w2, _b2, d2, h1); Update(_w1, _b1, d1, x);
    }

    private static void Update(float[,] weights, float[] bias, float[] delta, float[] input)
    {
        for (var i = 0; i < weights.GetLength(0); i++)
        {
            bias[i] -= LearningRate * delta[i];
            for (var j = 0; j < input.Length; j++) weights[i, j] -= LearningRate * delta[i] * input[j];
        }
    }

    private static float Dot(float[,] weights, int row, float[] input)
    {
        var sum = 0f;
        for (var i = 0; i < input.Length; i++) sum += weights[row, i] * input[i];
        return sum;
    }
    private static float Relu(float x) => Math.Max(0, x);
    private static float Sigmoid(float x) => 1f / (1f + MathF.Exp(Math.Clamp(-x, -20f, 20f)));
    private static void Init(float[,] weights, Random random, float scale)
    {
        for (var i = 0; i < weights.GetLength(0); i++)
            for (var j = 0; j < weights.GetLength(1); j++)
                weights[i, j] = (float)(random.NextDouble() * 2 - 1) * scale;
    }
}
