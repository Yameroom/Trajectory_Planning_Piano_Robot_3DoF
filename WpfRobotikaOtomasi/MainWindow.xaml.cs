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

            // Konfigurasi slider
            sliderPW.Minimum = 500;
            sliderPW.Maximum = 2500;
            sliderPW.TickFrequency = 100;
            sliderPW.IsSnapToTickEnabled = true;
            sliderPW.SmallChange = 100;
            sliderPW.LargeChange = 100;

            // **Posisi awal di tengah**
            sliderPW.Value = 1500;            // tengah dari 500..2500
            txtInterpolasi.Text = "1500";

            // Event: update realtime (kontinu)
            sliderPW.ValueChanged += SliderPW_ValueChanged;

            // Isi COM list
            cmbPorts.ItemsSource = SerialPort.GetPortNames();
            if (cmbPorts.Items.Count > 0) cmbPorts.SelectedIndex = 0;

            // Tutup port saat window ditutup (biar COM gak ngunci)
            this.Closing += (_, __) => { try { if (serialPort?.IsOpen == true) serialPort.Close(); } catch { } };
        }

        private void InitializeSerialPort()
        {
            serialPort = new SerialPort
            {
                BaudRate = 9600,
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
                    if (cmbPorts.SelectedItem == null) { MessageBox.Show("Pilih COM port dulu."); return; }
                    serialPort.PortName = cmbPorts.SelectedItem.ToString();
                    serialPort.Open();
                    isConnected = true;
                    btnConnect.Content = "Disconnect";
                }
                catch (Exception ex) { MessageBox.Show("Error membuka port: " + ex.Message); }
            }
            else
            {
                try
                {
                    if (serialPort.IsOpen) serialPort.Close();
                    isConnected = false;
                    btnConnect.Content = "Open Port";
                }
                catch (Exception ex) { MessageBox.Show("Error menutup port: " + ex.Message); }
            }
        }

        // === REALTIME SEND ===
        private void SliderPW_ValueChanged(object sender, System.Windows.RoutedPropertyChangedEventArgs<double> e)
        {
            int value = ((int)sliderPW.Value / 100) * 100; // jaga tetap kelipatan 100
            if (sliderPW.Value != value) sliderPW.Value = value; // snap manual (biar pasti 100-steps)

            if (txtInterpolasi != null) txtInterpolasi.Text = value.ToString();

            // kirim kontinu ke Hercules/SSC-32
            if (isConnected && serialPort != null && serialPort.IsOpen)
            {
<<<<<<< HEAD
                string command = $"#5 P{value} T1000";
                // kirim CR+LF: SSC-32 butuh CR, LF untuk baris baru di Hercules
                try { serialPort.Write(command + "\r\n"); } catch (Exception ex) { MessageBox.Show("Gagal kirim: " + ex.Message); }
=======
                int value = (int)sliderPW.Value;
                string command = $"#5 P{value} T100\r";
                try
                {
                    serialPort.Write(command);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Gagal mengirim data: " + ex.Message);
                }
>>>>>>> c9fc034511d13fe26fe12b4e37ccd1df72501576
            }
        }
    }
}