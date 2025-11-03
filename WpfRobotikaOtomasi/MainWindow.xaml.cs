using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

using System.Globalization;
using System.IO.Ports;
using System.Windows;
using System.Windows.Threading;
using OxyPlot;
using OxyPlot.Series;
using OxyPlot.Axes;


namespace WpfRobotikaOtomasi
{
    public partial class MainWindow : Window
    {
        private SerialPort serialPort;
        private bool isConnected = false;

        private PlotModel JointPlotModel;
        private LineSeries trajectoryPath;  // menyimpan lintasan end-effector

        public MainWindow()
        {
            InitializeComponent();
            // Inisialisasi model chart kosong
            JointPlotModel = new PlotModel { Title = "Arm Trajectory" };
            trajectoryPath = new LineSeries
            {
                Color = OxyColors.OrangeRed,
                StrokeThickness = 1.5,
                Title = "End-effector Path"
            };
            JointPlotModel.Series.Add(trajectoryPath);

            m_chart.Model = JointPlotModel;

            InitializeComponent();
            InitializeSerialPort();

            // Deteksi semua COM port yang tersedia
            cmbPort.ItemsSource = SerialPort.GetPortNames();

            // Pilih default jika ada
            if (cmbPort.Items.Count > 0)
                cmbPort.SelectedIndex = 0;

        }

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

            // Tambahkan handler untuk data yang diterima (biar tidak error saat ada input dari board)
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

                    // Set robot ke posisi awal servo default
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

        private void BtnOrigin_Click(object sender, RoutedEventArgs e)
        {
            if (serialPort != null && serialPort.IsOpen)
            {
                SendCommand("#0", 1500);
                SendCommand("#1", 2234);
                SendCommand("#2", 1530);
                SendCommand("#3", 1555);

                MessageBox.Show("Robot kembali ke origin pose.", "Origin Pose");
            }
            else
            {
                MessageBox.Show("Port belum terbuka. Silakan Connect terlebih dahulu.");
            }
        }


        private void SendCommand(string channel, int pulse)
        {
            if (serialPort != null && serialPort.IsOpen)
            {
                string command = $"{channel}P{pulse}\r\n";
                serialPort.Write(command);
            }
        }





        private ScatterSeries? endEffectorTrail;


        private void ArmDraw(double sdt1, double sdt2, double sdt3)
        {
            // Ambil nilai link dari TextBox
            double a1 = double.TryParse(m_a1.Text, out double tempA1) ? tempA1 : 0;
            double a2 = double.TryParse(m_a2.Text, out double tempA2) ? tempA2 : 0;
            double a3 = double.TryParse(m_a3.Text, out double tempA3) ? tempA3 : 0;

            // Konversi derajat ke radian
            sdt1 *= Math.PI / 180;
            sdt2 *= Math.PI / 180;
            sdt3 *= Math.PI / 180;

            // Hitung koordinat setiap joint (global Cartesian)
            double kx = a1 * Math.Cos(sdt1);
            double ky = a1 * Math.Sin(sdt1);

            double px = a2 * Math.Cos(sdt1 + sdt2) + kx;
            double py = a2 * Math.Sin(sdt1 + sdt2) + ky;

            double qx = a3 * Math.Cos(sdt1 + sdt2 + sdt3) + px;
            double qy = a3 * Math.Sin(sdt1 + sdt2 + sdt3) + py;

            // ==== UPDATE GRAFIK ====

            // Hapus semua gambar sebelumnya, kecuali lintasan global
            JointPlotModel.Series.Clear();

            // Tambahkan kembali lintasan global yang sudah ada
            if (trajectoryPath != null)
                JointPlotModel.Series.Add(trajectoryPath);

            // Tambahkan titik lintasan baru (end-effector)
            if (trajectoryPath == null)
            {
                trajectoryPath = new LineSeries
                {
                    Color = OxyColors.OrangeRed,
                    StrokeThickness = 1.5,
                    Title = "End-effector Path"
                };
                JointPlotModel.Series.Add(trajectoryPath);
            }

            trajectoryPath.Points.Add(new DataPoint(qx, qy));

            // Gambar link pertama
            var link1 = new LineSeries { Color = OxyColors.Blue, StrokeThickness = 2 };
            link1.Points.Add(new DataPoint(0, 0));
            link1.Points.Add(new DataPoint(kx, ky));

            // Gambar link kedua
            var link2 = new LineSeries { Color = OxyColors.Green, StrokeThickness = 2 };
            link2.Points.Add(new DataPoint(kx, ky));
            link2.Points.Add(new DataPoint(px, py));

            // Gambar link ketiga
            var link3 = new LineSeries { Color = OxyColors.Red, StrokeThickness = 2 };
            link3.Points.Add(new DataPoint(px, py));
            link3.Points.Add(new DataPoint(qx, qy));

            // Tambahkan titik end-effector (bola hitam)
            var ee = new ScatterSeries { MarkerType = MarkerType.Circle, MarkerFill = OxyColors.Black, MarkerSize = 3 };
            ee.Points.Add(new ScatterPoint(qx, qy));

            // Masukkan semua komponen ke model plot
            JointPlotModel.Series.Add(link1);
            JointPlotModel.Series.Add(link2);
            JointPlotModel.Series.Add(link3);
            JointPlotModel.Series.Add(ee);

            // === BATAS AREA PLOT GLOBAL ===
            double maxRange = a1 + a2 + a3;
            JointPlotModel.Axes.Clear();
            JointPlotModel.Axes.Add(new LinearAxis
            {
                Position = AxisPosition.Bottom,
                Minimum = -maxRange,
                Maximum = maxRange,
                Title = "X (mm)"
            });
            JointPlotModel.Axes.Add(new LinearAxis
            {
                Position = AxisPosition.Left,
                Minimum = -maxRange,
                Maximum = maxRange,
                Title = "Y (mm)"
            });

            // Refresh plot
            JointPlotModel.InvalidatePlot(true);
        }





        private void InverseKinematic1(double iqx, double iqy, double iorientasi)
        {
            // Ambil panjang link dari textbox
            double a1 = double.TryParse(m_a1.Text, out double tempA1) ? tempA1 : 0;
            double a2 = double.TryParse(m_a2.Text, out double tempA2) ? tempA2 : 0;
            double a3 = double.TryParse(m_a3.Text, out double tempA3) ? tempA3 : 0;

            // Variabel sementara
            double teta1, teta2, teta3;
            double ipx, ipy;

            // Hitung posisi pergelangan tangan (joint ke-2)
            ipx = iqx - a3 * Math.Cos(iorientasi * Math.PI / 180);
            ipy = iqy - a3 * Math.Sin(iorientasi * Math.PI / 180);

            // Hitung teta2 menggunakan hukum cosinus
            teta2 = (Math.Pow(ipx, 2) + Math.Pow(ipy, 2) - Math.Pow(a1, 2) - Math.Pow(a2, 2)) / (2 * a1 * a2);

            // Batasi nilai agar tidak keluar dari domain acos
            if (teta2 >= 1.0) teta2 = 1.0;
            else if (teta2 <= -1.0) teta2 = -1.0;

            // Dapatkan teta2 dalam radian
            teta2 = Math.Acos(teta2);

            // Hitung teta1
            double k1 = a2 * Math.Sin(teta2);
            double k2 = a1 + a2 * Math.Cos(teta2);
            teta1 = Math.Atan2(ipy, ipx) - Math.Atan2(k1, k2);

            // Konversi ke derajat
            double teta1_deg = teta1 * 180 / Math.PI;
            double teta2_deg = teta2 * 180 / Math.PI;
            double teta3_deg = iorientasi - teta2_deg - teta1_deg;

            // Batasi nilai agar tidak keluar 0–180 derajat
            teta1_deg = Math.Clamp(teta1_deg, 0, 180);
            teta2_deg = Math.Clamp(teta2_deg, 0, 180);
            teta3_deg = Math.Clamp(teta3_deg, 0, 180);

            // Gambar posisi hasil inverse kinematic
            ArmDraw(teta1_deg, teta2_deg, teta3_deg);

            


            // (Opsional) tampilkan hasil di textbox teta
            m_teta1_0.Text = teta1_deg.ToString("F2");
            m_teta2_0.Text = teta2_deg.ToString("F2");
            m_teta3_0.Text = teta3_deg.ToString("F2");
        }

        private int AngleToPulse(double angle)
        {
            // Sesuaikan mapping PWM kamu (biasanya 500–2500 µs untuk 0–180°)
            double minPulse = 500;
            double maxPulse = 2500;
            double pulse = minPulse + (angle / 180.0) * (maxPulse - minPulse);
            return (int)pulse;
        }


        // Variabel global untuk trajectory
        private double[] teta1, teta2, teta3;
        private int n = 0;               // index titik saat ini
        private int m_n_val = 0;         // jumlah titik
        private double totalTime = 0;    // total waktu
        private DispatcherTimer timer;   // pengganti SetTimer()
        private bool modePath = true;    // true = Time/Path, false = Time/Track

        private void BtnCalculateJoint_Click(object sender, RoutedEventArgs e)
        {
            m_join_list.Items.Clear();

            // Ambil input dari textbox
            double t1_0 = double.TryParse(m_teta1_0.Text, out double tt1_0) ? tt1_0 : 0;
            double t2_0 = double.TryParse(m_teta2_0.Text, out double tt2_0) ? tt2_0 : 0;
            double t3_0 = double.TryParse(m_teta3_0.Text, out double tt3_0) ? tt3_0 : 0;

            double t1_1 = double.TryParse(m_teta1_1.Text, out double tt1_1) ? tt1_1 : 0;
            double t2_1 = double.TryParse(m_teta2_1.Text, out double tt2_1) ? tt2_1 : 0;
            double t3_1 = double.TryParse(m_teta3_1.Text, out double tt3_1) ? tt3_1 : 0;

            m_n_val = int.TryParse(m_n.Text, out int n_val) ? n_val : 0;

            // Alokasikan array trajectory
            teta1 = new double[m_n_val + 1];
            teta2 = new double[m_n_val + 1];
            teta3 = new double[m_n_val + 1];

            // Hitung interpolasi linear tiap titik
            for (int i = 0; i <= m_n_val; i++)
            {
                teta1[i] = t1_1 - ((t1_1 - t1_0) / m_n_val) * (m_n_val - i);
                teta2[i] = t2_1 - ((t2_1 - t2_0) / m_n_val) * (m_n_val - i);
                teta3[i] = t3_1 - ((t3_1 - t3_0) / m_n_val) * (m_n_val - i);


                // Tambahkan ke ListView (sebagai teks)
                string row = $"{i,3} {teta1[i],6:F1} {teta2[i],6:F1} {teta3[i],6:F1}";
                m_join_list.Items.Add(row);
            }

            MessageBox.Show("Joint trajectory calculated successfully.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnRunJoint_Click(object sender, RoutedEventArgs e)
        {
            if (teta1 == null || teta1.Length == 0)
            {
                MessageBox.Show("Please calculate joint trajectory first!");
                return;
            }

            totalTime = double.TryParse(m_t.Text, out double t_val) ? t_val : 1000;
            modePath = path.IsChecked == true; // path = Time/Path, track = Time/Track
            n = 0;

            // Buat timer
            timer = new DispatcherTimer();
            timer.Tick += Timer_Tick;

            if (modePath)
                timer.Interval = TimeSpan.FromMilliseconds(totalTime);
            else
                timer.Interval = TimeSpan.FromMilliseconds(totalTime / m_n_val);

            timer.Start();
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            if (n <= m_n_val)
            {
                // Gambar posisi ke-n di chart
                ArmDraw(teta1[n], teta2[n], teta3[n]);

                // === Kirim ke robot jika port terbuka ===
                if (serialPort != null && serialPort.IsOpen)
                {
                    int servo1 = AngleToPulse(teta1[n]);
                    int servo2 = AngleToPulse(teta2[n]);
                    int servo3 = AngleToPulse(teta3[n]);

                    SendCommand("#0", servo1);
                    SendCommand("#1", servo2);
                    SendCommand("#2", servo3);
                }

                n++;
            }
            else
            {
                timer.Stop();
                MessageBox.Show("Joint space trajectory complete!", "Done", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }


        private double[] qx, qy, orientasi;
        private bool spaceMode = false;  // true = workspace, false = jointspace

        private void BtnCalculateWork_Click(object sender, RoutedEventArgs e)
        {
            m_work_list.Items.Clear();

            // Ambil input dari TextBox
            double qx0 = double.TryParse(m_qx_0.Text, out double tqx0) ? tqx0 : 0;
            double qy0 = double.TryParse(m_qy_0.Text, out double tqy0) ? tqy0 : 0;
            double o0 = double.TryParse(m_orientasi_0.Text, out double to0) ? to0 : 0;

            double qx1 = double.TryParse(m_qx_1.Text, out double tqx1) ? tqx1 : 0;
            double qy1 = double.TryParse(m_qy_1.Text, out double tqy1) ? tqy1 : 0;
            double o1 = double.TryParse(m_orientasi_1.Text, out double to1) ? to1 : 0;

            m_n_val = int.TryParse(m_n.Text, out int n_val) ? n_val : 0;

            // Alokasikan array trajectory
            qx = new double[m_n_val + 1];
            qy = new double[m_n_val + 1];
            orientasi = new double[m_n_val + 1];

            // Hitung interpolasi linear di ruang kerja
            for (int i = 0; i <= m_n_val; i++)
            {
                qx[i] = qx1 - ((qx1 - qx0) / m_n_val) * (m_n_val - i);
                qy[i] = qy1 - ((qy1 - qy0) / m_n_val) * (m_n_val - i);
                orientasi[i] = o1 - ((o1 - o0) / m_n_val) * (m_n_val - i);


                string row = $"{i,3} {qx[i],6:F1} {qy[i],6:F1} {orientasi[i],6:F1}";
                m_work_list.Items.Add(row);
            }

            MessageBox.Show("Work space trajectory calculated successfully.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnRunWork_Click(object sender, RoutedEventArgs e)
        {
            if (qx == null || qx.Length == 0)
            {
                MessageBox.Show("Please calculate work trajectory first!");
                return;
            }

            totalTime = double.TryParse(m_t.Text, out double t_val) ? t_val : 1000;
            modePath = path.IsChecked == true; // true = Time/Path
            n = 0;
            spaceMode = true;

            timer = new DispatcherTimer();
            timer.Tick += Timer_Tick_Work;

            if (modePath)
                timer.Interval = TimeSpan.FromMilliseconds(totalTime);
            else
                timer.Interval = TimeSpan.FromMilliseconds(totalTime / m_n_val);

            timer.Start();
        }

        private void Timer_Tick_Work(object? sender, EventArgs e)
        {
            if (n <= m_n_val)
            {
                // Hitung IK untuk titik ke-n
                double iqx = qx[n];
                double iqy = qy[n];
                double iorientasi = orientasi[n];

                // Dapatkan sudut hasil inverse
                double a1 = double.TryParse(m_a1.Text, out double ta1) ? ta1 : 0;
                double a2 = double.TryParse(m_a2.Text, out double ta2) ? ta2 : 0;
                double a3 = double.TryParse(m_a3.Text, out double ta3) ? ta3 : 0;

                double ipx = iqx - a3 * Math.Cos(iorientasi * Math.PI / 180);
                double ipy = iqy - a3 * Math.Sin(iorientasi * Math.PI / 180);
                double teta2 = (Math.Pow(ipx, 2) + Math.Pow(ipy, 2) - Math.Pow(a1, 2) - Math.Pow(a2, 2)) / (2 * a1 * a2);
                teta2 = Math.Clamp(teta2, -1.0, 1.0);
                teta2 = Math.Acos(teta2);
                double k1 = a2 * Math.Sin(teta2);
                double k2 = a1 + a2 * Math.Cos(teta2);
                double teta1 = Math.Atan2(ipy, ipx) - Math.Atan2(k1, k2);
                double teta1_deg = teta1 * 180 / Math.PI;
                double teta2_deg = teta2 * 180 / Math.PI;
                double teta3_deg = iorientasi - teta1_deg - teta2_deg;

                // Gambar di chart
                ArmDraw(teta1_deg, teta2_deg, teta3_deg);

                // === Kirim servo command ke robot ===
                if (serialPort != null && serialPort.IsOpen)
                {
                    int servo1 = AngleToPulse(teta1_deg);
                    int servo2 = AngleToPulse(teta2_deg);
                    int servo3 = AngleToPulse(teta3_deg);

                    SendCommand("#0", servo1);
                    SendCommand("#1", servo2);
                    SendCommand("#2", servo3);
                }

                n++;
            }
            else
            {
                timer.Stop();
                MessageBox.Show("Work space trajectory complete!", "Done", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }



        private int jenis = 0; // 0 = Time/Path, 1 = Time/Track

        private void BtnClearPath_Click(object sender, RoutedEventArgs e)
        {
            trajectoryPath.Points.Clear();
            JointPlotModel.InvalidatePlot(true);
        }




        private void Path_Checked(object sender, RoutedEventArgs e)
        {
            jenis = 0;
            modePath = true;
        }

        private void Track_Checked(object sender, RoutedEventArgs e)
        {
            jenis = 1;
            modePath = false;
        }
        












    }
}