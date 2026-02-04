// Machine Learning Algorithms from Scratch
// Neural Network, Linear/Logistic Regression, Gradient Descent

using System;
using System.Collections.Generic;
using System.Linq;

namespace MachineLearning
{
    // ===== MATRIX OPERATIONS =====
    public class Matrix
    {
        public double[,] Data { get; private set; }
        public int Rows { get; private set; }
        public int Cols { get; private set; }

        public Matrix(int rows, int cols)
        {
            Rows = rows;
            Cols = cols;
            Data = new double[rows, cols];
        }

        public Matrix(double[,] data)
        {
            Rows = data.GetLength(0);
            Cols = data.GetLength(1);
            Data = (double[,])data.Clone();
        }

        public double this[int row, int col]
        {
            get => Data[row, col];
            set => Data[row, col] = value;
        }

        public static Matrix operator +(Matrix a, Matrix b)
        {
            if (a.Rows != b.Rows || a.Cols != b.Cols)
                throw new ArgumentException("Matrix dimensions must match");
            
            var result = new Matrix(a.Rows, a.Cols);
            for (int i = 0; i < a.Rows; i++)
                for (int j = 0; j < a.Cols; j++)
                    result[i, j] = a[i, j] + b[i, j];
            return result;
        }

        public static Matrix operator -(Matrix a, Matrix b)
        {
            if (a.Rows != b.Rows || a.Cols != b.Cols)
                throw new ArgumentException("Matrix dimensions must match");
            
            var result = new Matrix(a.Rows, a.Cols);
            for (int i = 0; i < a.Rows; i++)
                for (int j = 0; j < a.Cols; j++)
                    result[i, j] = a[i, j] - b[i, j];
            return result;
        }

        public static Matrix operator *(Matrix a, Matrix b)
        {
            if (a.Cols != b.Rows)
                throw new ArgumentException("Invalid matrix dimensions for multiplication");
            
            var result = new Matrix(a.Rows, b.Cols);
            for (int i = 0; i < a.Rows; i++)
                for (int j = 0; j < b.Cols; j++)
                    for (int k = 0; k < a.Cols; k++)
                        result[i, j] += a[i, k] * b[k, j];
            return result;
        }

        public static Matrix operator *(Matrix a, double scalar)
        {
            var result = new Matrix(a.Rows, a.Cols);
            for (int i = 0; i < a.Rows; i++)
                for (int j = 0; j < a.Cols; j++)
                    result[i, j] = a[i, j] * scalar;
            return result;
        }

        public Matrix Transpose()
        {
            var result = new Matrix(Cols, Rows);
            for (int i = 0; i < Rows; i++)
                for (int j = 0; j < Cols; j++)
                    result[j, i] = Data[i, j];
            return result;
        }

        public Matrix ApplyFunction(Func<double, double> func)
        {
            var result = new Matrix(Rows, Cols);
            for (int i = 0; i < Rows; i++)
                for (int j = 0; j < Cols; j++)
                    result[i, j] = func(Data[i, j]);
            return result;
        }

        public Matrix ElementwiseMultiply(Matrix other)
        {
            if (Rows != other.Rows || Cols != other.Cols)
                throw new ArgumentException("Matrix dimensions must match");
            
            var result = new Matrix(Rows, Cols);
            for (int i = 0; i < Rows; i++)
                for (int j = 0; j < Cols; j++)
                    result[i, j] = Data[i, j] * other[i, j];
            return result;
        }

        public double Sum()
        {
            double sum = 0;
            for (int i = 0; i < Rows; i++)
                for (int j = 0; j < Cols; j++)
                    sum += Data[i, j];
            return sum;
        }

        public Matrix SumColumns()
        {
            var result = new Matrix(Rows, 1);
            for (int i = 0; i < Rows; i++)
                for (int j = 0; j < Cols; j++)
                    result[i, 0] += Data[i, j];
            return result;
        }

        public void Print(string name = "Matrix")
        {
            Console.WriteLine($"\n{name} ({Rows}x{Cols}):");
            for (int i = 0; i < Math.Min(5, Rows); i++)
            {
                for (int j = 0; j < Math.Min(5, Cols); j++)
                {
                    Console.Write($"{Data[i, j],8:F4} ");
                }
                if (Cols > 5) Console.Write("...");
                Console.WriteLine();
            }
            if (Rows > 5) Console.WriteLine("...");
        }
    }

    // ===== ACTIVATION FUNCTIONS =====
    public static class Activations
    {
        public static double Sigmoid(double x) => 1.0 / (1.0 + Math.Exp(-x));
        
        public static double SigmoidDerivative(double x)
        {
            double s = Sigmoid(x);
            return s * (1 - s);
        }

        public static double ReLU(double x) => Math.Max(0, x);
        
        public static double ReLUDerivative(double x) => x > 0 ? 1 : 0;

        public static double Tanh(double x) => Math.Tanh(x);
        
        public static double TanhDerivative(double x)
        {
            double t = Math.Tanh(x);
            return 1 - t * t;
        }
    }

    // ===== LINEAR REGRESSION =====
    public class LinearRegression
    {
        private Matrix _weights;
        private double _bias;
        private readonly double _learningRate;
        private List<double> _lossHistory = new();

        public LinearRegression(double learningRate = 0.01)
        {
            _learningRate = learningRate;
        }

        public void Fit(Matrix X, Matrix y, int epochs = 1000)
        {
            int n = X.Rows;
            int m = X.Cols;
            
            // Initialize weights
            _weights = new Matrix(m, 1);
            var random = new Random(42);
            for (int i = 0; i < m; i++)
                _weights[i, 0] = random.NextDouble() * 0.01;
            _bias = 0;

            // Gradient descent
            for (int epoch = 0; epoch < epochs; epoch++)
            {
                // Forward pass
                var predictions = X * _weights;
                for (int i = 0; i < n; i++)
                    predictions[i, 0] += _bias;

                // Calculate loss (MSE)
                var errors = predictions - y;
                double loss = 0;
                for (int i = 0; i < n; i++)
                    loss += errors[i, 0] * errors[i, 0];
                loss /= (2 * n);
                _lossHistory.Add(loss);

                // Backward pass
                var dW = (X.Transpose() * errors) * (1.0 / n);
                double dB = errors.Sum() / n;

                // Update parameters
                _weights = _weights - (dW * _learningRate);
                _bias -= _learningRate * dB;

                if (epoch % 100 == 0)
                    Console.WriteLine($"Epoch {epoch}: Loss = {loss:F6}");
            }
        }

        public Matrix Predict(Matrix X)
        {
            var predictions = X * _weights;
            for (int i = 0; i < predictions.Rows; i++)
                predictions[i, 0] += _bias;
            return predictions;
        }

        public void PrintWeights()
        {
            Console.WriteLine("\nLinear Regression Weights:");
            _weights.Print("Weights");
            Console.WriteLine($"Bias: {_bias:F4}");
        }
    }

    // ===== LOGISTIC REGRESSION =====
    public class LogisticRegression
    {
        private Matrix _weights;
        private double _bias;
        private readonly double _learningRate;
        private List<double> _lossHistory = new();

        public LogisticRegression(double learningRate = 0.1)
        {
            _learningRate = learningRate;
        }

        public void Fit(Matrix X, Matrix y, int epochs = 1000)
        {
            int n = X.Rows;
            int m = X.Cols;
            
            // Initialize weights
            _weights = new Matrix(m, 1);
            var random = new Random(42);
            for (int i = 0; i < m; i++)
                _weights[i, 0] = random.NextDouble() * 0.01;
            _bias = 0;

            // Gradient descent
            for (int epoch = 0; epoch < epochs; epoch++)
            {
                // Forward pass
                var z = X * _weights;
                for (int i = 0; i < n; i++)
                    z[i, 0] += _bias;
                
                var predictions = z.ApplyFunction(Activations.Sigmoid);

                // Calculate loss (Binary Cross-Entropy)
                double loss = 0;
                for (int i = 0; i < n; i++)
                {
                    double p = predictions[i, 0];
                    double yVal = y[i, 0];
                    loss -= yVal * Math.Log(p + 1e-15) + (1 - yVal) * Math.Log(1 - p + 1e-15);
                }
                loss /= n;
                _lossHistory.Add(loss);

                // Backward pass
                var errors = predictions - y;
                var dW = (X.Transpose() * errors) * (1.0 / n);
                double dB = errors.Sum() / n;

                // Update parameters
                _weights = _weights - (dW * _learningRate);
                _bias -= _learningRate * dB;

                if (epoch % 100 == 0)
                    Console.WriteLine($"Epoch {epoch}: Loss = {loss:F6}");
            }
        }

        public Matrix Predict(Matrix X)
        {
            var z = X * _weights;
            for (int i = 0; i < z.Rows; i++)
                z[i, 0] += _bias;
            return z.ApplyFunction(Activations.Sigmoid);
        }

        public Matrix PredictClasses(Matrix X)
        {
            var probabilities = Predict(X);
            return probabilities.ApplyFunction(p => p >= 0.5 ? 1 : 0);
        }

        public double CalculateAccuracy(Matrix X, Matrix y)
        {
            var predictions = PredictClasses(X);
            int correct = 0;
            for (int i = 0; i < y.Rows; i++)
                if (Math.Abs(predictions[i, 0] - y[i, 0]) < 0.01)
                    correct++;
            return (double)correct / y.Rows;
        }
    }

    // ===== NEURAL NETWORK =====
    public class NeuralNetwork
    {
        private List<int> _layerSizes;
        private List<Matrix> _weights;
        private List<Matrix> _biases;
        private double _learningRate;
        private List<double> _lossHistory = new();

        public NeuralNetwork(List<int> layerSizes, double learningRate = 0.1)
        {
            _layerSizes = layerSizes;
            _learningRate = learningRate;
            _weights = new List<Matrix>();
            _biases = new List<Matrix>();

            var random = new Random(42);
            for (int i = 0; i < layerSizes.Count - 1; i++)
            {
                // Xavier initialization
                double scale = Math.Sqrt(2.0 / layerSizes[i]);
                var w = new Matrix(layerSizes[i], layerSizes[i + 1]);
                for (int r = 0; r < w.Rows; r++)
                    for (int c = 0; c < w.Cols; c++)
                        w[r, c] = (random.NextDouble() * 2 - 1) * scale;
                
                _weights.Add(w);
                _biases.Add(new Matrix(1, layerSizes[i + 1]));
            }
        }

        private (List<Matrix>, List<Matrix>) Forward(Matrix X)
        {
            var activations = new List<Matrix> { X };
            var zValues = new List<Matrix>();

            Matrix a = X;
            for (int i = 0; i < _weights.Count; i++)
            {
                var z = a * _weights[i];
                
                // Add bias
                for (int row = 0; row < z.Rows; row++)
                    for (int col = 0; col < z.Cols; col++)
                        z[row, col] += _biases[i][0, col];
                
                zValues.Add(z);
                
                // Apply activation (sigmoid for all layers)
                a = z.ApplyFunction(Activations.Sigmoid);
                activations.Add(a);
            }

            return (activations, zValues);
        }

        public void Train(Matrix X, Matrix y, int epochs = 1000, int batchSize = 32)
        {
            int n = X.Rows;
            
            for (int epoch = 0; epoch < epochs; epoch++)
            {
                // Forward pass
                var (activations, zValues) = Forward(X);
                var predictions = activations[^1];

                // Calculate loss
                double loss = 0;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < predictions.Cols; j++)
                    {
                        double p = predictions[i, j];
                        double yVal = y[i, j];
                        loss += (p - yVal) * (p - yVal);
                    }
                loss /= (2 * n * predictions.Cols);
                _lossHistory.Add(loss);

                // Backpropagation
                var deltas = new List<Matrix>();
                
                // Output layer delta
                var delta = predictions - y;
                var sigmoidDeriv = zValues[^1].ApplyFunction(Activations.SigmoidDerivative);
                delta = delta.ElementwiseMultiply(sigmoidDeriv);
                deltas.Add(delta);

                // Hidden layers deltas
                for (int i = _weights.Count - 2; i >= 0; i--)
                {
                    delta = delta * _weights[i + 1].Transpose();
                    sigmoidDeriv = zValues[i].ApplyFunction(Activations.SigmoidDerivative);
                    delta = delta.ElementwiseMultiply(sigmoidDeriv);
                    deltas.Insert(0, delta);
                }

                // Update weights and biases
                for (int i = 0; i < _weights.Count; i++)
                {
                    var gradient = activations[i].Transpose() * deltas[i];
                    _weights[i] = _weights[i] - (gradient * (_learningRate / n));
                    
                    // Update biases
                    for (int j = 0; j < _biases[i].Cols; j++)
                    {
                        double biasGrad = 0;
                        for (int k = 0; k < deltas[i].Rows; k++)
                            biasGrad += deltas[i][k, j];
                        _biases[i][0, j] -= _learningRate * biasGrad / n;
                    }
                }

                if (epoch % 100 == 0)
                {
                    Console.WriteLine($"Epoch {epoch}: Loss = {loss:F6}");
                }
            }
        }

        public Matrix Predict(Matrix X)
        {
            var (activations, _) = Forward(X);
            return activations[^1];
        }

        public double CalculateAccuracy(Matrix X, Matrix y)
        {
            var predictions = Predict(X);
            int correct = 0;
            
            for (int i = 0; i < y.Rows; i++)
            {
                int predictedClass = 0;
                int actualClass = 0;
                double maxPred = predictions[i, 0];
                double maxActual = y[i, 0];
                
                for (int j = 0; j < predictions.Cols; j++)
                {
                    if (predictions[i, j] > maxPred)
                    {
                        maxPred = predictions[i, j];
                        predictedClass = j;
                    }
                    if (y[i, j] > maxActual)
                    {
                        maxActual = y[i, j];
                        actualClass = j;
                    }
                }
                
                if (predictedClass == actualClass)
                    correct++;
            }
            
            return (double)correct / y.Rows;
        }
    }

    // ===== DATASET UTILITIES =====
    public class Dataset
    {
        public static (Matrix X, Matrix y) GenerateLinearData(int samples = 100, int features = 1, double noise = 0.1)
        {
            var random = new Random(42);
            var X = new Matrix(samples, features);
            var y = new Matrix(samples, 1);
            
            // True weights
            var trueWeights = new double[features];
            for (int i = 0; i < features; i++)
                trueWeights[i] = random.NextDouble() * 2 + 1;
            double trueBias = random.NextDouble() * 2;

            for (int i = 0; i < samples; i++)
            {
                double yVal = trueBias;
                for (int j = 0; j < features; j++)
                {
                    X[i, j] = random.NextDouble() * 10;
                    yVal += trueWeights[j] * X[i, j];
                }
                y[i, 0] = yVal + (random.NextDouble() * 2 - 1) * noise;
            }

            return (X, y);
        }

        public static (Matrix X, Matrix y) GenerateBinaryClassificationData(int samples = 100, int features = 2)
        {
            var random = new Random(42);
            var X = new Matrix(samples, features);
            var y = new Matrix(samples, 1);

            for (int i = 0; i < samples; i++)
            {
                for (int j = 0; j < features; j++)
                {
                    X[i, j] = random.NextDouble() * 4 - 2;
                }
                
                // Create non-linear boundary
                double sum = 0;
                for (int j = 0; j < features; j++)
                    sum += X[i, j] * X[i, j];
                
                y[i, 0] = sum > features ? 1 : 0;
            }

            return (X, y);
        }

        public static (Matrix X, Matrix y) GenerateXORData(int samplesPerClass = 50)
        {
            var random = new Random(42);
            int total = samplesPerClass * 4;
            var X = new Matrix(total, 2);
            var y = new Matrix(total, 1);

            int idx = 0;
            // Class 0: (0,0) and (1,1)
            for (int i = 0; i < samplesPerClass; i++)
            {
                X[idx, 0] = random.NextDouble() * 0.5;
                X[idx, 1] = random.NextDouble() * 0.5;
                y[idx, 0] = 0;
                idx++;
            }
            for (int i = 0; i < samplesPerClass; i++)
            {
                X[idx, 0] = 0.5 + random.NextDouble() * 0.5;
                X[idx, 1] = 0.5 + random.NextDouble() * 0.5;
                y[idx, 0] = 0;
                idx++;
            }
            
            // Class 1: (0,1) and (1,0)
            for (int i = 0; i < samplesPerClass; i++)
            {
                X[idx, 0] = random.NextDouble() * 0.5;
                X[idx, 1] = 0.5 + random.NextDouble() * 0.5;
                y[idx, 0] = 1;
                idx++;
            }
            for (int i = 0; i < samplesPerClass; i++)
            {
                X[idx, 0] = 0.5 + random.NextDouble() * 0.5;
                X[idx, 1] = random.NextDouble() * 0.5;
                y[idx, 0] = 1;
                idx++;
            }

            return (X, y);
        }
    }

    // ===== METRICS =====
    public class Metrics
    {
        public static double MeanSquaredError(Matrix yTrue, Matrix yPred)
        {
            double sum = 0;
            for (int i = 0; i < yTrue.Rows; i++)
                for (int j = 0; j < yTrue.Cols; j++)
                {
                    double diff = yTrue[i, j] - yPred[i, j];
                    sum += diff * diff;
                }
            return sum / (yTrue.Rows * yTrue.Cols);
        }

        public static double R2Score(Matrix yTrue, Matrix yPred)
        {
            double meanY = 0;
            for (int i = 0; i < yTrue.Rows; i++)
                meanY += yTrue[i, 0];
            meanY /= yTrue.Rows;

            double ssRes = 0, ssTot = 0;
            for (int i = 0; i < yTrue.Rows; i++)
            {
                double diff = yTrue[i, 0] - yPred[i, 0];
                ssRes += diff * diff;
                
                double diffMean = yTrue[i, 0] - meanY;
                ssTot += diffMean * diffMean;
            }

            return 1 - (ssRes / ssTot);
        }
    }

    // ===== MAIN PROGRAM =====
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== Machine Learning from Scratch ===\n");

            // Demo 1: Linear Regression
            Console.WriteLine("\n========== LINEAR REGRESSION ==========");
            var (X_linear, y_linear) = Dataset.GenerateLinearData(samples: 200, features: 3, noise: 1.0);
            
            var linearModel = new LinearRegression(learningRate: 0.01);
            linearModel.Fit(X_linear, y_linear, epochs: 500);
            
            var predictions_linear = linearModel.Predict(X_linear);
            double mse = Metrics.MeanSquaredError(y_linear, predictions_linear);
            double r2 = Metrics.R2Score(y_linear, predictions_linear);
            
            Console.WriteLine($"\nFinal MSE: {mse:F4}");
            Console.WriteLine($"R² Score: {r2:F4}");
            linearModel.PrintWeights();

            // Demo 2: Logistic Regression
            Console.WriteLine("\n\n========== LOGISTIC REGRESSION ==========");
            var (X_logistic, y_logistic) = Dataset.GenerateBinaryClassificationData(samples: 200, features: 2);
            
            var logisticModel = new LogisticRegression(learningRate: 0.5);
            logisticModel.Fit(X_logistic, y_logistic, epochs: 500);
            
            double accuracy = logisticModel.CalculateAccuracy(X_logistic, y_logistic);
            Console.WriteLine($"\nAccuracy: {accuracy * 100:F2}%");

            // Demo 3: Neural Network (XOR problem)
            Console.WriteLine("\n\n========== NEURAL NETWORK (XOR) ==========");
            var (X_xor, y_xor) = Dataset.GenerateXORData(samplesPerClass: 50);
            
            var nn = new NeuralNetwork(new List<int> { 2, 8, 4, 1 }, learningRate: 0.5);
            nn.Train(X_xor, y_xor, epochs: 2000);
            
            double nn_accuracy = nn.CalculateAccuracy(X_xor, y_xor);
            Console.WriteLine($"\nNeural Network Accuracy: {nn_accuracy * 100:F2}%");

            // Test predictions
            Console.WriteLine("\nXOR Test Predictions:");
            var testX = new Matrix(new double[,] { {0.1, 0.1}, {0.9, 0.1}, {0.1, 0.9}, {0.9, 0.9} });
            var testPred = nn.Predict(testX);
            
            for (int i = 0; i < testX.Rows; i++)
            {
                Console.WriteLine($"Input: ({testX[i, 0]:F1}, {testX[i, 1]:F1}) => " +
                    $"Output: {testPred[i, 0]:F4} (Class: {(testPred[i, 0] > 0.5 ? 1 : 0)})");
            }

            Console.WriteLine("\n=== All Demos Complete ===");
        }
    }
}
