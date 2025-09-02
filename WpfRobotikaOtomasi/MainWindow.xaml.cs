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

            // Set range slider
            sliderPW.Minimum = 500;
            sliderPW.Maximum = 2500;

            // Event handler slider
            sliderPW.ValueChanged += SliderPW_ValueChanged;
            sliderPW.PreviewMouseLeftButtonUp += SliderPW_MouseLeftButtonUp;

            // Isi combo box port
            cmbPorts.ItemsSource = SerialPort.GetPortNames();
            if (cmbPorts.Items.Count > 0)
                cmbPorts.SelectedIndex = 0;
        }

        private void InitializeSerialPort()
        {
            serialPort = new SerialPort();
            serialPort.DataReceived += SerialPort_DataReceived;
        }

        private void SerialPort_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                string data = serialPort.ReadExisting();
                Dispatcher.Invoke(() =>
                {
                    // Jika ingin ditampilkan di console atau debug window
                    Console.WriteLine("Data masuk: " + data);
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    MessageBox.Show("Error membaca data: " + ex.Message);
                });
            }
        }

        private void BtnConnect_Click(object sender, RoutedEventArgs e)
        {
            if (!isConnected)
            {
                try
                {
                    serialPort.PortName = cmbPorts.SelectedItem.ToString();
                    serialPort.BaudRate = 9600;
                    serialPort.Open();
                    isConnected = true;
                    btnConnect.Content = "Disconnect";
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
                    if (serialPort != null && serialPort.IsOpen)
                        serialPort.Close();
                    isConnected = false;
                    btnConnect.Content = "Open Port";
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error menutup port: " + ex.Message);
                }
            }
        }

        private void SliderPW_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (txtInterpolasi != null)
                txtInterpolasi.Text = ((int)sliderPW.Value).ToString();
        }

        private void SliderPW_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (isConnected && serialPort != null && serialPort.IsOpen)
            {
                int value = (int)sliderPW.Value;
                string command = $"#5 P{value} T1000\r";
                try
                {
                    serialPort.Write(command);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Gagal mengirim data: " + ex.Message);
                }
            }
        }
    }
}