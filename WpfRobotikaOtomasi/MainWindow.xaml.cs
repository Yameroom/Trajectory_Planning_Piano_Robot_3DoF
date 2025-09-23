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

using System.IO.Ports;
using System.Windows;
using System.Windows.Threading;

namespace WpfRobotikaOtomasi
{
    public partial class MainWindow : Window
    {
        private SerialPort serialPort;
        private bool isConnected = false;

        public MainWindow()
        {
            InitializeComponent();
            InitializeSerialPort();

            // Set default values for Min and Max for each servo
            txtMin0.Text = "2400";  // Default Min = 2410 for servo 0
            txtMax0.Text = "590";   // Default Max = 610 for servo 0

            txtMin1.Text = "2410";  // Default Min = 2450 for servo 1
            txtMax1.Text = "510";   // Default Max = 510 for servo 1

            txtMin2.Text = "2500";  // Default Min = 2500 for servo 2
            txtMax2.Text = "560";   // Default Max = 560 for servo 2

            txtMin3.Text = "2500";  // Default Min = 2410 for servo 3
            txtMax3.Text = "610";   // Default Max = 610 for servo 3

            // Slider configuration for each servo
            sliderPW0.Minimum = 0;
            sliderPW0.Maximum = 180;
            sliderPW0.TickFrequency = 1;
            sliderPW0.IsSnapToTickEnabled = true;
            sliderPW0.SmallChange = 1;
            sliderPW0.LargeChange = 1;

            sliderPW1.Minimum = -90;
            sliderPW1.Maximum = 90;
            sliderPW1.TickFrequency = 1;
            sliderPW1.IsSnapToTickEnabled = true;
            sliderPW1.SmallChange = 1;
            sliderPW1.LargeChange = 1;

            sliderPW2.Minimum = -90;
            sliderPW2.Maximum = 90;
            sliderPW2.TickFrequency = 1;
            sliderPW2.IsSnapToTickEnabled = true;
            sliderPW2.SmallChange = 1;
            sliderPW2.LargeChange = 1;

            sliderPW3.Minimum = 0;
            sliderPW3.Maximum = 180;
            sliderPW3.TickFrequency = 1;
            sliderPW3.IsSnapToTickEnabled = true;
            sliderPW3.SmallChange = 1;
            sliderPW3.LargeChange = 1;

            // Set initial slider positions and textboxes
            sliderPW0.Value = 90;
            txtSudut0.Text = "90";
            txtInterpolasi0.Text = "1510";

            sliderPW1.Value = 0;
            txtSudut1.Text = "0";
            txtInterpolasi1.Text = "2450";

            sliderPW2.Value = 0;
            txtSudut2.Text = "0";
            txtInterpolasi2.Text = "1470";

            sliderPW3.Value = 90;
            txtSudut3.Text = "0";
            txtInterpolasi3.Text = "1500";

            // Event handlers for updating each servo's value
            sliderPW0.ValueChanged += SliderPW0_ValueChanged;
            sliderPW1.ValueChanged += SliderPW1_ValueChanged;
            sliderPW2.ValueChanged += SliderPW2_ValueChanged;
            sliderPW3.ValueChanged += SliderPW3_ValueChanged;

            // Handle TextBox changes for Min, Max, and Sudut for each servo
            txtMin0.TextChanged += (sender, e) => UpdateMinMax0();
            txtMax0.TextChanged += (sender, e) => UpdateMinMax0();
            txtMin1.TextChanged += (sender, e) => UpdateMinMax1();
            txtMax1.TextChanged += (sender, e) => UpdateMinMax1();
            txtMin2.TextChanged += (sender, e) => UpdateMinMax2();
            txtMax2.TextChanged += (sender, e) => UpdateMinMax2();
            txtMin3.TextChanged += (sender, e) => UpdateMinMax3();
            txtMax3.TextChanged += (sender, e) => UpdateMinMax3();

            // Isi COM list
            cmbPorts.ItemsSource = SerialPort.GetPortNames();
            if (cmbPorts.Items.Count > 0) cmbPorts.SelectedIndex = 0;

            // Tutup port saat window ditutup (biar COM gak ngunci)
            this.Closing += (_, __) => { try { if (serialPort?.IsOpen == true) serialPort.Close(); } catch { } };
        }

        private double min0 = 2400, max0 = 590;
        private double min1 = 2450, max1 = 510;
        private double min2 = 2500, max2 = 560;
        private double min3 = 2500, max3 = 610;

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
            serialPort.DataReceived += (s, e) => { try { _ = serialPort.ReadExisting(); } catch { } };
        }

        private void BtnConnect_Click(object sender, RoutedEventArgs e)
        {
            if (!isConnected)
            {
                try
                {
                    if (cmbPorts.SelectedItem == null)
                    {
                        MessageBox.Show("Pilih COM port dulu.");
                        return;
                    }

                    serialPort.PortName = cmbPorts.SelectedItem.ToString();
                    serialPort.Open();
                    isConnected = true;
                    btnConnect.Content = "Disconnect";

                    // === Kirim posisi awal servo saat konek ===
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
                    btnConnect.Content = "Open Port";
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error menutup port: " + ex.Message);
                }
            }
        }

        // === REALTIME SEND ===
        private void SliderPW0_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            double sudut = sliderPW0.Value;
            double y0 = min0 + (max0 - min0) * (sudut - 0) / 180; // Servo 0
            txtSudut0.Text = sudut.ToString("0");
            txtInterpolasi0.Text = y0.ToString("0");
            SendCommand("#0", y0);
        }

        private void SliderPW1_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            double sudut = sliderPW1.Value;
            double y1 = min1 + (max1 - min1) * (sudut - (-90)) / 180; // Servo 1
            txtSudut1.Text = sudut.ToString("0");
            txtInterpolasi1.Text = y1.ToString("0");
            SendCommand("#1", y1);
        }

        private void SliderPW2_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            double sudut = sliderPW2.Value;
            double y2 = min2 + (max2 - min2) * (sudut - (-90)) / 180; // Servo 2
            txtSudut2.Text = sudut.ToString("0");
            txtInterpolasi2.Text = y2.ToString("0");
            SendCommand("#2", y2);
        }

        private void SliderPW3_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            double sudut = sliderPW3.Value;
            double y3 = min3 + (max3 - min3) * (sudut - 0) / 180; // Servo 3
            txtSudut3.Text = sudut.ToString("0");
            txtInterpolasi3.Text = y3.ToString("0");
            SendCommand("#3", y3);
        }

        private void SendCommand(string servoId, double y)
        {
            if (isConnected && serialPort != null && serialPort.IsOpen)
            {
                string command = $"{servoId} P{(int)y} T1000 ";
                byte[] data = Encoding.ASCII.GetBytes(command + "\r\n\0");
                try
                {
                    serialPort.Write(data, 0, data.Length);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Gagal kirim: " + ex.Message);
                }
            }
        }

        private void BtnBuka_Capit(object sender, RoutedEventArgs e)
        {
            // Format: "#channel Pposisi T1000"
            SendCommand("#4", 1210);
        }

        private void BtnTutup_Capit(object sender, RoutedEventArgs e)
        {
            SendCommand("#4", 2500);
        }


        private void UpdateMinMax0()
        {
            double.TryParse(txtMin0.Text, out min0);
            double.TryParse(txtMax0.Text, out max0);
        }

        private void UpdateMinMax1()
        {
            double.TryParse(txtMin1.Text, out min1);
            double.TryParse(txtMax1.Text, out max1);
        }

        private void UpdateMinMax2()
        {
            double.TryParse(txtMin2.Text, out min2);
            double.TryParse(txtMax2.Text, out max2);
        }

        private void UpdateMinMax3()
        {
            double.TryParse(txtMin3.Text, out min3);
            double.TryParse(txtMax3.Text, out max3);
        }
    }
}