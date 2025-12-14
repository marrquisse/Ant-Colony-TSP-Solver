using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using LiveCharts;
using LiveCharts.Wpf;

namespace TSP_AntColony_WPF
{
    public partial class MainWindow : Window
    {
        const int NumCities = 200;
        const int MaxDistance = 50;
        const int NumAnts = 45;
        const double Alpha = 3.0;
        const double Beta = 2.0;
        const double Rho = 0.3;
        const int MaxIterations = 1000;
        const int LogStep = 20;

        int[,] Distances = new int[NumCities, NumCities];
        double[,] Pheromones = new double[NumCities, NumCities];
        Random RandomGen = new Random();

        public SeriesCollection SeriesCollection { get; set; }
        public Func<double, string> YFormatter { get; set; }
        public ChartValues<double> LValues { get; set; }

        public MainWindow()
        {
            InitializeComponent();

            LValues = new ChartValues<double>();
            SeriesCollection = new SeriesCollection
            {
                new LineSeries
                {
                    Title = "L (Довжина)",
                    Values = LValues,
                    PointGeometry = DefaultGeometries.Circle,
                    PointGeometrySize = 6,
                    LineSmoothness = 0,
                    StrokeThickness = 2
                }
            };

            YFormatter = value => value.ToString("N0");
            DataContext = this;
        }

        struct AntResult
        {
            public List<int> Path;
            public int Length;
        }

        private void GenerateGraph()
        {
            for (int i = 0; i < NumCities; i++)
            {
                for (int j = 0; j < NumCities; j++)
                {
                    if (i == j)
                    {
                        Distances[i, j] = 0;
                    }
                    else
                    {
                        Distances[i, j] = RandomGen.Next(0, MaxDistance + 1);
                    }
                }
            }
        }

        private int SolveGreedy()
        {
            int startCity = RandomGen.Next(NumCities);
            bool[] visited = new bool[NumCities];
            visited[startCity] = true;
            int totalLength = 0;
            int currentCity = startCity;

            for (int count = 1; count < NumCities; count++)
            {
                int nearestCity = -1;
                int minDist = int.MaxValue;

                for (int i = 0; i < NumCities; i++)
                {
                    if (!visited[i] && Distances[currentCity, i] > 0)
                    {
                        if (Distances[currentCity, i] < minDist)
                        {
                            minDist = Distances[currentCity, i];
                            nearestCity = i;
                        }
                    }
                }
                if (nearestCity == -1) return int.MaxValue;

                visited[nearestCity] = true;
                totalLength += minDist;
                currentCity = nearestCity;
            }

            if (Distances[currentCity, startCity] > 0)
            {
                totalLength += Distances[currentCity, startCity];
                return totalLength;
            }

            return int.MaxValue;
        }

        private void InitializePheromones(double initValue)
        {
            for (int i = 0; i < NumCities; i++)
                for (int j = 0; j < NumCities; j++)
                    Pheromones[i, j] = initValue;
        }

        private List<AntResult> MoveAnts()
        {
            var results = new List<AntResult>();

            var startNodes = Enumerable.Range(0, NumCities)
                                       .OrderBy(x => RandomGen.Next())
                                       .Take(NumAnts)
                                       .ToList();

            foreach (int startCity in startNodes)
            {
                List<int> path = new List<int> { startCity };
                bool[] visited = new bool[NumCities];
                visited[startCity] = true;
                int currentCity = startCity;
                int pathLength = 0;
                bool isStuck = false;

                for (int step = 0; step < NumCities - 1; step++)
                {
                    int nextCity = SelectNextCity(currentCity, visited);

                    if (nextCity == -1)
                    {
                        isStuck = true;
                        break;
                    }

                    path.Add(nextCity);
                    visited[nextCity] = true;
                    pathLength += Distances[currentCity, nextCity];
                    currentCity = nextCity;
                }

                if (!isStuck)
                {
                    int distHome = Distances[currentCity, startCity];
                    if (distHome > 0)
                    {
                        pathLength += distHome;
                        results.Add(new AntResult { Path = path, Length = pathLength });
                    }
                }
            }
            return results;
        }

        private int SelectNextCity(int currentCity, bool[] visited)
        {
            List<int> candidates = new List<int>();
            List<double> probs = new List<double>();
            double sumProb = 0.0;

            for (int i = 0; i < NumCities; i++)
            {
                if (!visited[i] && Distances[currentCity, i] > 0)
                {
                    candidates.Add(i);

                    double tau = Pheromones[currentCity, i];
                    double eta = 1.0 / Distances[currentCity, i];

                    double p = Math.Pow(tau, Alpha) * Math.Pow(eta, Beta);

                    probs.Add(p);
                    sumProb += p;
                }
            }

            if (candidates.Count == 0 || sumProb <= 0) return -1;

            double randomPoint = RandomGen.NextDouble() * sumProb;
            double currentSum = 0.0;

            for (int i = 0; i < candidates.Count; i++)
            {
                currentSum += probs[i];
                if (randomPoint <= currentSum)
                    return candidates[i];
            }

            return candidates.Last();
        }

        private void UpdatePheromones(List<AntResult> antPaths)
        {
            for (int i = 0; i < NumCities; i++)
            {
                for (int j = 0; j < NumCities; j++)
                {
                    Pheromones[i, j] *= (1.0 - Rho);

                    if (Pheromones[i, j] < 0.0001) Pheromones[i, j] = 0.0001;
                }
            }

            double Q = 1000.0;

            foreach (var ant in antPaths)
            {
                double deposit = Q / ant.Length;

                for (int i = 0; i < ant.Path.Count; i++)
                {
                    int u = ant.Path[i];
                    int v = ant.Path[(i + 1) % ant.Path.Count];

                    Pheromones[u, v] += deposit;
                    Pheromones[v, u] += deposit;
                }
            }
        }

        private void UpdateUI(Action action)
        {
            Dispatcher.Invoke(action, DispatcherPriority.Background);
        }

        private async void btnRun_Click(object sender, RoutedEventArgs e)
        {
            btnRun.IsEnabled = false;
            LValues.Clear();
            txtOutput.Clear();
            txtOutput.AppendText("Ітерація\tL (Довжина)\n");

            lblStatus.Text = "Статус: Генерація графа...";

            await Task.Run(() =>
            {
                GenerateGraph();

                UpdateUI(() => lblStatus.Text = "Статус: Жадібний алгоритм...");
                int greedyL = SolveGreedy();

                if (greedyL == int.MaxValue)
                {
                    UpdateUI(() =>
                    {
                        lblStatus.Text = "Помилка: Граф незв'язний. Спробуйте ще раз.";
                        btnRun.IsEnabled = true;
                    });
                    return;
                }

                UpdateUI(() => txtOutput.AppendText($"Start(Gr)\t{greedyL}\n"));

                InitializePheromones(NumAnts / (double)greedyL);

                int globalBestLength = greedyL;

                for (int iteration = 1; iteration <= MaxIterations; iteration++)
                {
                    var completedAnts = MoveAnts();

                    if (completedAnts.Count > 0)
                    {
                        int iterBest = completedAnts.Min(a => a.Length);
                        if (iterBest < globalBestLength)
                        {
                            globalBestLength = iterBest;
                        }
                    }

                    UpdatePheromones(completedAnts);

                    if (iteration % LogStep == 0 || iteration == 1)
                    {
                        int currentIter = iteration;
                        int currentBest = globalBestLength;

                        UpdateUI(() =>
                        {
                            LValues.Add(currentBest);
                            txtOutput.AppendText($"{currentIter}\t\t{currentBest}\n");
                            txtOutput.ScrollToEnd();
                            lblStatus.Text = $"Статус: Ітерація {currentIter} / {MaxIterations}. Кращий: {currentBest}";
                        });
                    }
                }

                UpdateUI(() =>
                {
                    lblStatus.Text = $"ГОТОВО! Найкращий шлях: {globalBestLength}";
                    btnRun.IsEnabled = true;
                });
            });
        }
    }
}