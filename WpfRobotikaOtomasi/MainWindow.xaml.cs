using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Series;
using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace WpfRobotikaOtomasi
{
    public class JointPoint
    {
        public int Index { get; set; }
        public double Theta1 { get; set; }
        public double Theta2 { get; set; }
        public double Theta3 { get; set; }
    }

    public class WorkPoint
    {
        public int Index { get; set; }
        public double Qx { get; set; }
        public double Qy { get; set; }
        public double Orientasi { get; set; } 
    }
    public partial class MainWindow : Window
    {
        // Serial
        private SerialPort serialPort;
        private bool isConnected = false;

        // Plot
        private PlotModel JointPlotModel;

        // persistent series
        private LineSeries trajectoryPath;
        private LineSeries link1Series;
        private LineSeries link2Series;
        private LineSeries link3Series;
        private ScatterSeries eeSeries;

        private List<WorkPoint> workTrajectoryList = new List<WorkPoint>();
        private List<JointPoint> jointTrajectoryList = new List<JointPoint>();

        private readonly List<LineSeries> ghostArms = new List<LineSeries>();
        private const int maxGhost = 120; 

        // Kinematics / trajectory
        private double[] teta1, teta2, teta3;
        private double[] qx, qy, orientasi;
        private int n = 0;
        private int m_n_val = 0;
        private double totalTime = 0;
        private DispatcherTimer timer;
        private bool modePath = true;
        private bool dryRunMode = true;
        private DispatcherTimer timerJoint;
        private bool dryRunJoint = true;
        private DispatcherTimer? timerWork;
        private bool dryRunWork = true; // true = hanya plot dulu
        private int nWork = 0;


        private const double DEFAULT_A1 = 110.0;
        private const double DEFAULT_A2 = 105.0;
        private const double DEFAULT_A3 = 85.0;

        public MainWindow()
        {
            InitializeComponent(); 

            try
            {
                if (m_a1 != null) m_a1.Text = DEFAULT_A1.ToString("F0");
                if (m_a2 != null) m_a2.Text = DEFAULT_A2.ToString("F0");
                if (m_a3 != null) m_a3.Text = DEFAULT_A3.ToString("F0");
            }
            catch { /* ignore if controls not present at construction time */ }

            InitializePlot();
            InitializeSerialPort();

            try
            {
                if (cmbPort != null)
                {
                    cmbPort.ItemsSource = SerialPort.GetPortNames();
                    if (cmbPort.Items.Count > 0) cmbPort.SelectedIndex = 0;
                }
            }
            catch { }

            timer = new DispatcherTimer();
            timer.Tick += Timer_Tick;

            InitializeServo4();
        }

        private double min4 = 1210;   // posisi tutup
        private double max4 = 2500;   // posisi buka penuh

        private void InitializeServo4()
        {
            // Set default nilai textbox (kalau kamu punya di UI)
            txtMin4.Text = min4.ToString();
            txtMax4.Text = max4.ToString();

            // Konfigurasi slider servo 4
            sliderPW4.Minimum = 0;      // 0% tutup
            sliderPW4.Maximum = 100;    // 100% buka penuh
            sliderPW4.TickFrequency = 1;
            sliderPW4.IsSnapToTickEnabled = true;
            sliderPW4.SmallChange = 1;
            sliderPW4.LargeChange = 1;
            sliderPW4.Value = 0; // mulai dari posisi tutup

            // Tampilkan nilai awal
            txtSudut4.Text = "0";
            txtInterpolasi4.Text = min4.ToString("0");

            // Event handler
            sliderPW4.ValueChanged += SliderPW4_ValueChanged;
            txtMin4.TextChanged += (s, e) => UpdateMinMax4();
            txtMax4.TextChanged += (s, e) => UpdateMinMax4();
        }

        //Serial Port
        private void InitializeSerialPort()
        {
            serialPort = new SerialPort
            {
                BaudRate = 115200,
                Parity = Parity.None,
                DataBits = 8,
                StopBits = StopBits.One,
                Handshake = Handshake.None,
                DtrEnable = true,
                RtsEnable = true,
                Encoding = Encoding.ASCII
            };

            serialPort.DataReceived += (s, e) =>
            {
                try { _ = serialPort.ReadExisting(); }
                catch { }
            };
        }

        private void BtnConnect_Click(object sender, RoutedEventArgs e)
        {
            if (!isConnected)
            {
                try
                {
                    if (cmbPort.SelectedItem == null)
                    {
                        MessageBox.Show("Pilih COM port dulu.");
                        return;
                    }

                    serialPort.PortName = cmbPort.SelectedItem.ToString();
                    serialPort.Open();
                    isConnected = true;
                    BtnConnect.Content = "Disconnect";

                    // origin
                    SendCommand("#0", 1500);
                    SendCommand("#1", 2234);
                    SendCommand("#2", 1530);
                    SendCommand("#3", 1555);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error membuka port: " + ex.Message);
                }
            }
            else
            {
                try
                {
                    if (serialPort.IsOpen) serialPort.Close();
                    isConnected = false;
                    BtnConnect.Content = "Open Port";
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error menutup port: " + ex.Message);
                }
            }
        }

        private void SendCommand(string servoId, double pulse, int time = 1000)
        {
            if (isConnected && serialPort != null && serialPort.IsOpen)
            {
                string command = $"{servoId} P{(int)pulse} T{time}";
                byte[] data = Encoding.ASCII.GetBytes(command + "\r\n\0");

                try
                {
                    serialPort.Write(data, 0, data.Length);
                    Console.WriteLine($"Sent: {command}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Gagal kirim data: " + ex.Message);
                }
            }
        }


        //Grafik Trajectory
        private void InitializePlot()
        {
            JointPlotModel = new PlotModel
            {
                Title = "Arm Trajectory",
                PlotAreaBorderColor = OxyColors.DarkGray,
                PlotAreaBorderThickness = new OxyThickness(1.0)
            };

            var xAxis = new LinearAxis
            {
                Position = AxisPosition.Bottom,
                Title = "X (mm)",
                MajorGridlineStyle = LineStyle.Solid,
                MinorGridlineStyle = LineStyle.Dot,
                MajorGridlineColor = OxyColor.FromRgb(180, 180, 180),
                MinorGridlineColor = OxyColor.FromRgb(220, 220, 220),
                MajorGridlineThickness = 1,
                MinorGridlineThickness = 0.7,
                MinimumPadding = 0.05,
                MaximumPadding = 0.05,
                MajorStep = Double.NaN, 
                MinorStep = Double.NaN,
                IsZoomEnabled = true,
                IsPanEnabled = true
            };

            var yAxis = new LinearAxis
            {
                Position = AxisPosition.Left,
                Title = "Y (mm)",
                MajorGridlineStyle = LineStyle.Solid,
                MinorGridlineStyle = LineStyle.Dot,
                MajorGridlineColor = OxyColor.FromRgb(180, 180, 180),
                MinorGridlineColor = OxyColor.FromRgb(220, 220, 220),
                MajorGridlineThickness = 1,
                MinorGridlineThickness = 0.7,
                MinimumPadding = 0.05,
                MaximumPadding = 0.05,
                IsZoomEnabled = true,
                IsPanEnabled = true
            };

            JointPlotModel.Axes.Add(xAxis);
            JointPlotModel.Axes.Add(yAxis);

            trajectoryPath = new LineSeries
            {
                Title = "End-effector Path",
                Color = OxyColors.OrangeRed,
                StrokeThickness = 1.6,
                LineStyle = LineStyle.Solid,
                MarkerType = MarkerType.None
            };

            link1Series = new LineSeries { Title = "Link1", Color = OxyColors.DodgerBlue, StrokeThickness = 2.8 };
            link2Series = new LineSeries { Title = "Link2", Color = OxyColors.LimeGreen, StrokeThickness = 2.8 };
            link3Series = new LineSeries { Title = "Link3", Color = OxyColors.IndianRed, StrokeThickness = 2.8 };

            eeSeries = new ScatterSeries
            {
                Title = "End-effector",
                MarkerType = MarkerType.Circle,
                MarkerSize = 4,
                MarkerFill = OxyColors.Black
            };

            JointPlotModel.Series.Add(trajectoryPath);
            JointPlotModel.Series.Add(link1Series);
            JointPlotModel.Series.Add(link2Series);
            JointPlotModel.Series.Add(link3Series);
            JointPlotModel.Series.Add(eeSeries);

            if (m_chart != null) m_chart.Model = JointPlotModel;
        }

        // Main draw that is called every frame with angles in degrees
        private void ArmDraw(double degT1, double degT2, double degT3)
        {
            double a1 = double.TryParse(m_a1?.Text, out double tmp1) ? tmp1 : DEFAULT_A1;
            double a2 = double.TryParse(m_a2?.Text, out double tmp2) ? tmp2 : DEFAULT_A2;
            double a3 = double.TryParse(m_a3?.Text, out double tmp3) ? tmp3 : DEFAULT_A3;

            double t1 = degT1 * Math.PI / 180.0;
            double t2 = degT2 * Math.PI / 180.0;
            double t3 = degT3 * Math.PI / 180.0;

            // forward kinematics (mm)
            double kx = a1 * Math.Cos(t1);
            double ky = a1 * Math.Sin(t1);

            double px = kx + a2 * Math.Cos(t1 + t2);
            double py = ky + a2 * Math.Sin(t1 + t2);

            double qx = px + a3 * Math.Cos(t1 + t2 + t3);
            double qy = py + a3 * Math.Sin(t1 + t2 + t3);

            AddGhostArm(kx, ky, px, py, qx, qy);

            trajectoryPath.Points.Add(new DataPoint(qx, qy));

            link1Series.Points.Clear();
            link1Series.Points.Add(new DataPoint(0, 0));
            link1Series.Points.Add(new DataPoint(kx, ky));

            link2Series.Points.Clear();
            link2Series.Points.Add(new DataPoint(kx, ky));
            link2Series.Points.Add(new DataPoint(px, py));

            link3Series.Points.Clear();
            link3Series.Points.Add(new DataPoint(px, py));
            link3Series.Points.Add(new DataPoint(qx, qy));

            eeSeries.Points.Clear();
            eeSeries.Points.Add(new ScatterPoint(qx, qy));

            EnsureSquareAutoscale(a1 + a2 + a3);

            JointPlotModel.InvalidatePlot(false);
        }

        private void AddGhostArm(double kx, double ky, double px, double py, double qx, double qy)
        {
            var g1 = new LineSeries
            {
                Color = OxyColors.LightGray,
                StrokeThickness = 0.7,
                LineStyle = LineStyle.Solid
            };
            g1.Points.Add(new DataPoint(0, 0));
            g1.Points.Add(new DataPoint(kx, ky));

            var g2 = new LineSeries
            {
                Color = OxyColors.LightGray,
                StrokeThickness = 0.7,
                LineStyle = LineStyle.Solid
            };
            g2.Points.Add(new DataPoint(kx, ky));
            g2.Points.Add(new DataPoint(px, py));

            var g3 = new LineSeries
            {
                Color = OxyColors.LightGray,
                StrokeThickness = 0.7,
                LineStyle = LineStyle.Solid
            };
            g3.Points.Add(new DataPoint(px, py));
            g3.Points.Add(new DataPoint(qx, qy));

            int insertIndex = 0;
            JointPlotModel.Series.Insert(insertIndex, g3);
            JointPlotModel.Series.Insert(insertIndex, g2);
            JointPlotModel.Series.Insert(insertIndex, g1);

            ghostArms.Add(g1);
            ghostArms.Add(g2);
            ghostArms.Add(g3);

            while (ghostArms.Count > maxGhost * 3)
            {
                var oldest = ghostArms[0];
                JointPlotModel.Series.Remove(oldest);
                ghostArms.RemoveAt(0);
            }
        }

        private void EnsureSquareAutoscale(double totalArmLen)
        {
            double minX = double.PositiveInfinity, maxX = double.NegativeInfinity, minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
            foreach (var s in JointPlotModel.Series)
            {
                if (s is LineSeries ls)
                {
                    foreach (var p in ls.Points)
                    {
                        if (p.X < minX) minX = p.X;
                        if (p.X > maxX) maxX = p.X;
                        if (p.Y < minY) minY = p.Y;
                        if (p.Y > maxY) maxY = p.Y;
                    }
                }
                else if (s is ScatterSeries ss)
                {
                    foreach (var p in ss.Points)
                    {
                        if (p.X < minX) minX = p.X;
                        if (p.X > maxX) maxX = p.X;
                        if (p.Y < minY) minY = p.Y;
                        if (p.Y > maxY) maxY = p.Y;
                    }
                }
            }

            // If no points yet, use symmetric range based on arm length
            if (!double.IsFinite(minX) || !double.IsFinite(minY) || !double.IsFinite(maxX) || !double.IsFinite(maxY))
            {
                double r = totalArmLen;
                minX = -r; maxX = r; minY = -r; maxY = r;
            }

            double padX = Math.Max(10.0, (maxX - minX) * 0.12);
            double padY = Math.Max(10.0, (maxY - minY) * 0.12);

            minX -= padX; maxX += padX; minY -= padY; maxY += padY;

            double xrange = maxX - minX;
            double yrange = maxY - minY;
            double size = Math.Max(xrange, yrange);

            double cx = (maxX + minX) / 2.0;
            double cy = (maxY + minY) / 2.0;

            double half = size / 2.0;
            double newMinX = cx - half;
            double newMaxX = cx + half;
            double newMinY = cy - half;
            double newMaxY = cy + half;

            if (JointPlotModel.Axes.Count >= 2)
            {
                var xAxis = JointPlotModel.Axes[0];
                var yAxis = JointPlotModel.Axes[1];
                xAxis.Zoom(newMinX, newMaxX);
                yAxis.Zoom(newMinY, newMaxY);
            }
        }
        private void BtnClearPath_Click(object sender, RoutedEventArgs e)
        {
            trajectoryPath.Points.Clear();
            eeSeries.Points.Clear();

            foreach (var g in ghostArms.ToList())
            {
                JointPlotModel.Series.Remove(g);
            }
            ghostArms.Clear();

            JointPlotModel.InvalidatePlot(true);
        }

        // angletopulse
        private int AngleToPulse(double angle, int servoID)
        {
            double pulse = 1500; // default fallback

            switch (servoID)
            {
                case 0: // Servo 0: 0–180°
                    pulse = Map(angle, 0, 180, 2400, 590);
                    break;

                case 1: // Servo 1: -90–90°, tengah = 2234
                    pulse = Map(angle, -90, 0, 2450, 2234);  // sisi kiri
                    if (angle > 0)
                        pulse = Map(angle, 0, 90, 2234, 510); // sisi kanan
                    break;

                case 2: // Servo 2: -90–90°, tengah = 1530
                    pulse = Map(angle, -90, 0, 2500, 1530);
                    if (angle > 0)
                        pulse = Map(angle, 0, 90, 1530, 560);
                    break;

                case 3: // Servo 3: -90–90°, tengah = 1555
                    pulse = Map(angle, -90, 0, 2500, 1555);
                    if (angle > 0)
                        pulse = Map(angle, 0, 90, 1555, 610);
                    break;
            }

            return (int)Math.Clamp(Math.Round(pulse), 500, 2500);
        }

        private double Map(double value, double fromMin, double fromMax, double toMin, double toMax)
        {
            return (value - fromMin) * (toMax - toMin) / (fromMax - fromMin) + toMin;
        }



        //Inverse Kinematics
        private (double t1_deg, double t2_deg, double t3_deg) InverseKinematic1(double iqx, double iqy, double iorientasi)
        {
            double a1 = double.TryParse(m_a1?.Text, out double ta1) ? ta1 : DEFAULT_A1;
            double a2 = double.TryParse(m_a2?.Text, out double ta2) ? ta2 : DEFAULT_A2;
            double a3 = double.TryParse(m_a3?.Text, out double ta3) ? ta3 : DEFAULT_A3;

            double phi = iorientasi * Math.PI / 180.0;
            double wx = iqx - a3 * Math.Cos(phi);
            double wy = iqy - a3 * Math.Sin(phi);

            double D = (wx * wx + wy * wy - a1 * a1 - a2 * a2) / (2 * a1 * a2);
            D = Math.Clamp(D, -1.0, 1.0);

            double t2 = -Math.Acos(D);
            double t1 = Math.Atan2(wy, wx) - Math.Atan2(a2 * Math.Sin(t2), a1 + a2 * Math.Cos(t2));
            double t3 = phi - t1 - t2;

            double t1_deg = t1 * 180.0 / Math.PI;
            double t2_deg = t2 * 180.0 / Math.PI;
            double t3_deg = t3 * 180.0 / Math.PI;

            return (t1_deg, t2_deg, t3_deg);
        }


        // Joint Space Representation
        private void BtnCalculateJoint_Click(object sender, RoutedEventArgs e)
        {
            jointTrajectoryList.Clear();
            m_join_list.ItemsSource = null;


            double t1_0 = double.TryParse(m_teta1_0?.Text, out double tt1_0) ? tt1_0 : 0;
            double t2_0 = double.TryParse(m_teta2_0?.Text, out double tt2_0) ? tt2_0 : 0;
            double t3_0 = double.TryParse(m_teta3_0?.Text, out double tt3_0) ? tt3_0 : 0;

            double t1_1 = double.TryParse(m_teta1_1?.Text, out double tt1_1) ? tt1_1 : 0;
            double t2_1 = double.TryParse(m_teta2_1?.Text, out double tt2_1) ? tt2_1 : 0;
            double t3_1 = double.TryParse(m_teta3_1?.Text, out double tt3_1) ? tt3_1 : 0;

            m_n_val = int.TryParse(m_n?.Text, out int n_val) ? Math.Max(0, n_val) : 0;
            int points = Math.Max(1, m_n_val);

            teta1 = new double[points + 1];
            teta2 = new double[points + 1];
            teta3 = new double[points + 1];

            for (int i = 0; i <= points; i++)
            {
                double alpha = (double)i / points;
                teta1[i] = t1_0 + (t1_1 - t1_0) * alpha;
                teta2[i] = t2_0 + (t2_1 - t2_0) * alpha;
                teta3[i] = t3_0 + (t3_1 - t3_0) * alpha;

                jointTrajectoryList.Add(new JointPoint
                {
                    Index = i,
                    Theta1 = teta1[i],
                    Theta2 = teta2[i],
                    Theta3 = teta3[i]
                });
            }

            m_join_list.ItemsSource = jointTrajectoryList;
            MessageBox.Show("Joint trajectory calculated successfully.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnRunJoint_Click(object sender, RoutedEventArgs e)
        {
            if (teta1 == null || teta1.Length == 0)
            {
                MessageBox.Show("Please calculate joint trajectory first!");
                return;
            }

            totalTime = double.TryParse(m_t?.Text, out double t_val) ? Math.Max(1, t_val) : 1000;
            modePath = path.IsChecked == true;
            n = 0;

            dryRunMode = true; // <<< tambahkan ini

            timer.Stop();
            timer.Tick -= Timer_Tick; // hapus handler lama kalau ada
            timer.Tick += Timer_Tick;

            int points = teta1.Length - 1;
            double interval = modePath ? totalTime : (totalTime / Math.Max(1, points));
            timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, interval));
            timer.Start();
        }


        private void Timer_Tick(object? sender, EventArgs e)
        {
            int points = teta1.Length - 1;
            if (n <= points)
            {
                ArmDraw(teta1[n], teta2[n], teta3[n]);

                // Hanya kirim ke robot kalau dryRunMode == false
                if (!dryRunMode && serialPort != null && serialPort.IsOpen)
                {
                    SendCommand("#0", AngleToPulse(teta1[n], 0));
                    SendCommand("#2", AngleToPulse(teta2[n], 2));
                    SendCommand("#3", AngleToPulse(teta3[n], 3));
                }

                n++;
            }
            else
            {
                timer.Stop();

                if (dryRunMode)
                {
                    // Tampilkan konfirmasi setelah plot terlihat
                    var result = MessageBox.Show(
                        "Trajectory sudah terlihat di plot. Kirim command ke robot?",
                        "Konfirmasi Robot",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);

                    if (result == MessageBoxResult.Yes)
                    {
                        n = 0;
                        dryRunMode = false;
                        timer.Start(); // jalankan timer lagi untuk real run
                    }
                }
                else
                {
                    MessageBox.Show("Joint space trajectory complete!", "Done", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }



        //Work Space Representation
        private void BtnCalculateWork_Click(object sender, RoutedEventArgs e)
        {
            workTrajectoryList.Clear();
            m_work_list.ItemsSource = null;


            double qx0 = double.TryParse(m_qx_0?.Text, out double tqx0) ? tqx0 : 0;
            double qy0 = double.TryParse(m_qy_0?.Text, out double tqy0) ? tqy0 : 0;
            double o0 = double.TryParse(m_orientasi_0?.Text, out double to0) ? to0 : 0;

            double qx1 = double.TryParse(m_qx_1?.Text, out double tqx1) ? tqx1 : 0;
            double qy1 = double.TryParse(m_qy_1?.Text, out double tqy1) ? tqy1 : 0;
            double o1 = double.TryParse(m_orientasi_1?.Text, out double to1) ? to1 : 0;

            m_n_val = int.TryParse(m_n?.Text, out int n_val) ? Math.Max(0, n_val) : 0;
            int points = Math.Max(1, m_n_val);

            qx = new double[points + 1];
            qy = new double[points + 1];
            orientasi = new double[points + 1];

            for (int i = 0; i <= points; i++)
            {
                double alpha = (double)i / points;
                qx[i] = qx0 + (qx1 - qx0) * alpha;
                qy[i] = qy0 + (qy1 - qy0) * alpha;
                orientasi[i] = o0 + (o1 - o0) * alpha;

                workTrajectoryList.Add(new WorkPoint
                {
                    Index = i,
                    Qx = qx[i],
                    Qy = qy[i],
                    Orientasi = orientasi[i]
                });
            }

            m_work_list.ItemsSource = workTrajectoryList;

            MessageBox.Show("Work space trajectory calculated successfully.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnRunWork_Click(object sender, RoutedEventArgs e)
        {
            if (qx == null || qx.Length == 0)
            {
                MessageBox.Show("Please calculate work trajectory first!");
                return;
            }

            totalTime = double.TryParse(m_t?.Text, out double t_val) ? Math.Max(1, t_val) : 1000;
            modePath = path.IsChecked == true;

            nWork = 0;
            dryRunWork = true; // <<< dry run dulu, plot trajectory tanpa kirim command
            timerWork?.Stop();
            timerWork = new DispatcherTimer();
            timerWork.Tick -= Timer_Tick_Work; // hapus handler lama
            timerWork.Tick += Timer_Tick_Work;

            int points = qx.Length - 1;
            double interval = modePath ? totalTime : (totalTime / Math.Max(1, points));
            timerWork.Interval = TimeSpan.FromMilliseconds(Math.Max(1, interval));
            timerWork.Start();
        }

        private void Timer_Tick_Work(object? sender, EventArgs e)
        {
            int points = qx.Length - 1;
            if (nWork <= points)
            {
                var (t1_deg, t2_deg, t3_deg) = InverseKinematic1(qx[nWork], qy[nWork], orientasi[nWork]);

                // Gambar posisi di plot
                ArmDraw(t1_deg, t2_deg, t3_deg);

                // Hanya kirim ke robot kalau dryRunWork == false
                if (!dryRunWork && serialPort != null && serialPort.IsOpen)
                {
                    SendCommand("#0", AngleToPulse(t1_deg, 0));
                    SendCommand("#2", AngleToPulse(t2_deg, 2));
                    SendCommand("#3", AngleToPulse(t3_deg, 3));
                }

                nWork++;
            }
            else
            {
                timerWork.Stop();

                if (dryRunWork)
                {
                    // Tampilkan konfirmasi setelah plot terlihat semua
                    var result = MessageBox.Show(
                        "Trajectory sudah terlihat di plot. Kirim command ke robot?",
                        "Konfirmasi Robot",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);

                    if (result == MessageBoxResult.Yes)
                    {
                        nWork = 0;
                        dryRunWork = false;
                        timerWork.Start(); // jalankan timer lagi untuk real run
                    }
                }
                else
                {
                    MessageBox.Show("Work space trajectory complete!", "Done", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }



        private void Path_Checked(object sender, RoutedEventArgs e)
        {
            modePath = true;
        }
        private void Track_Checked(object sender, RoutedEventArgs e)
        {
            modePath = false;
        }

        private void BtnOrigin_Click(object sender, RoutedEventArgs e)
        {
            // Reset index trajectory
            n = 0;
            nWork = 0;

            double t1_deg = 90;   
            double t2_deg = 0;    
            double t3_deg = 0;   

            // Update plot ke posisi origin
            ArmDraw(t1_deg, t2_deg, t3_deg);

            if (serialPort != null && serialPort.IsOpen)
            {
                SendCommand("#0", 1500);
                SendCommand("#1", 2234);
                SendCommand("#2", 1530);
                SendCommand("#3", 1555);
                SendCommand("#4", 2500);
            }

            MessageBox.Show("Robot kembali ke origin pose.", "Origin Pose", MessageBoxButton.OK, MessageBoxImage.Information);
        }


        private void BtnMovePoint_Click(object sender, RoutedEventArgs e)
        {
            if (m_join_list.SelectedItem is JointPoint selectedPoint)
            {
                double t1 = selectedPoint.Theta1;
                double t2 = selectedPoint.Theta2;
                double t3 = selectedPoint.Theta3;

                // Tampilkan posisi di plot
                ArmDraw(t1, t2, t3);

                // Kirim ke servo 0, 2, 3 (bukan servo 1)
                if (serialPort != null && serialPort.IsOpen)
                {
                    int servo0 = AngleToPulse(t1, 0);
                    int servo2 = AngleToPulse(t2, 2);
                    int servo3 = AngleToPulse(t3, 3);

                    SendCommand("#0", servo0);
                    SendCommand("#2", servo2);
                    SendCommand("#3", servo3);
                }
            }
            else
            {
                MessageBox.Show("Please select a point in the joint list first.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnMoveWorkPoint_Click(object sender, RoutedEventArgs e)
        {
            if (m_work_list.SelectedItem is WorkPoint selectedPoint)
            {
                double iqx = selectedPoint.Qx;
                double iqy = selectedPoint.Qy;
                double iorientasi = selectedPoint.Orientasi;

                double a1 = double.TryParse(m_a1?.Text, out double ta1) ? ta1 : DEFAULT_A1;
                double a2 = double.TryParse(m_a2?.Text, out double ta2) ? ta2 : DEFAULT_A2;
                double a3 = double.TryParse(m_a3?.Text, out double ta3) ? ta3 : DEFAULT_A3;

                // Inverse Kinematic
                var (t1_deg, t2_deg, t3_deg) = InverseKinematic1(iqx, iqy, iorientasi);

                // Gambar posisi di plot
                ArmDraw(t1_deg, t2_deg, t3_deg);

                // Kirim ke servo
                if (serialPort != null && serialPort.IsOpen)
                {
                    int servo0 = AngleToPulse(t1_deg, 0);
                    int servo2 = AngleToPulse(t2_deg, 2);
                    int servo3 = AngleToPulse(t3_deg, 3);

                    SendCommand("#0", servo0);
                    SendCommand("#2", servo2);
                    SendCommand("#3", servo3);
                }
            }
            else
            {
                MessageBox.Show("Please select a point in the work list first.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void SliderPW4_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            double persen = sliderPW4.Value; // 0–100
            double y4 = min4 + (max4 - min4) * (persen / 100.0);

            txtSudut4.Text = persen.ToString("0");
            txtInterpolasi4.Text = y4.ToString("0");

            SendCommand("#4", y4); // Kirim perintah ke servo 4
        }

        private void UpdateMinMax4()
        {
            double.TryParse(txtMin4.Text, out min4);
            double.TryParse(txtMax4.Text, out max4);
        }
    }
}
