using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace Setup
{
    public partial class Wizard : Window
    {
        CancellationTokenSource operation;
        bool ready, upgrading;
        string destination;
        readonly bool motion = SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;

        public Wizard()
        {
            InitializeComponent();
            double scale = Math.Min(1, Math.Min((SystemParameters.WorkArea.Width-12)/Width, (SystemParameters.WorkArea.Height-12)/Height));
            Width *= scale;
            Height *= scale;
            VersionLabel.Text = "Windows x64   ·   Version " + Payload.Version;
            Footnote.Text = $"{Math.Ceiling(Payload.Size/1048576d)} MiB required";
        }

        void OnLoad(object sender, RoutedEventArgs args)
        {
            BuildScene();
            if (motion)
            {
                void Drift(TranslateTransform transform, DependencyProperty property, double range, int seconds)
                {
                    transform.BeginAnimation(property, new DoubleAnimation(-range,range,TimeSpan.FromSeconds(seconds)){
                        EasingFunction = new SineEase { EasingMode=EasingMode.EaseInOut }, AutoReverse=true, RepeatBehavior=RepeatBehavior.Forever
                    });
                }
                Drift(Sky,TranslateTransform.XProperty,6,12);
                Drift(Hills,TranslateTransform.XProperty,-11,12);
                Drift(FloatTiles,TranslateTransform.YProperty,4,2);
                Drift(Logo,TranslateTransform.YProperty,2.5,2);
                var rng = new Random(24);
                for (int i=0; i<18; ++i)
                {
                    var size = 1 + rng.NextDouble()*2;
                    var star = new Ellipse { Height=size, Width=size, Fill=Brushes.White };
                    System.Windows.Controls.Canvas.SetLeft(star, rng.Next(255,632));
                    System.Windows.Controls.Canvas.SetTop(star, rng.Next(8,69));
                    Stars.Children.Add(star);
                    star.BeginAnimation(OpacityProperty, new DoubleAnimation(.06,.93,TimeSpan.FromSeconds(.9+rng.NextDouble()*2)){
                        AutoReverse=true, RepeatBehavior=RepeatBehavior.Forever
                    });
                }
                Reveal();
            }
            try
            {
                destination = InstallEngine.Existing(out upgrading);
                if (destination != null && !upgrading) { Finish(true); return; }
                Location.Text = destination ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Plyfinch");
                if (upgrading)
                {
                    Location.IsReadOnly = true;
                    Browse.IsEnabled = false;
                    Heading.Text = "Update Plyfinch";
                    Subtitle.Text = "Close Plyfinch first. Your saved workspaces and settings will stay in place.";
                    SetAction("Update");
                }
                Primary.Focus();
            }
            catch (Exception ex) { Alert.Text = ex.Message; Primary.IsEnabled = false; }
        }

        void SetAction(string label)
        {
            ActionText.Text = label;
            AutomationProperties.SetName(Primary,label);
        }

        void Reveal()
        {
            if (!motion) return;
            Slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(13,0,TimeSpan.FromMilliseconds(320)){
                EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut }});
            ContentPane.BeginAnimation(OpacityProperty,new DoubleAnimation(.15,1,TimeSpan.FromMilliseconds(245)));
        }

        void Drag(object sender, MouseButtonEventArgs args)
        {
            if (args.LeftButton == MouseButtonState.Pressed) DragMove();
        }

        void PickFolder(object sender, RoutedEventArgs args)
        {
            try
            {
                string start = Location.Text;
                while (!string.IsNullOrWhiteSpace(start) && !Directory.Exists(start))
                    start = Path.GetDirectoryName(start);
                var selected = FolderPicker.Choose(new WindowInteropHelper(this).Handle,start);
                if (selected == null) return;
                Location.Text = string.Equals(Path.GetFileName(selected),"Plyfinch",StringComparison.OrdinalIgnoreCase)
                    ? selected : Path.Combine(selected,"Plyfinch");
                Location.CaretIndex = Location.Text.Length;
                Location.ScrollToEnd();
            }
            catch { Alert.Text = "Couldn't open that folder. Enter the installation path in the box."; }
        }

        void Edited(object sender, RoutedEventArgs args) { if (Alert != null) Alert.Text = ""; }

        async void PrimaryClick(object sender, RoutedEventArgs args)
        {
            if (operation != null) return;
            if (ready)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(Path.Combine(destination,"Plyfinch.exe")) { WorkingDirectory = destination, UseShellExecute = true });
                    Close();
                }
                catch { Alert.Text = "Couldn't open Plyfinch. Check the app in Windows Installed apps."; }
                return;
            }
            string input = Location.Text;
            bool shortcut = Desktop.IsChecked == true;
            var source = operation = new CancellationTokenSource();
            Alert.Text = "";
            Heading.Text = upgrading ? "Updating Plyfinch" : "Installing Plyfinch";
            Subtitle.Text = "Setting up your workspace manager on this PC.";
            ProgressPane.Visibility = Visibility.Visible;
            Options.Visibility = Primary.Visibility = Visibility.Collapsed;
            Dismiss.IsEnabled = false;
            SceneState(1);
            ShowProgress(0,"Checking your folder");
            Reveal();
            try
            {
                await Task.Run(() =>
                {
                    destination = InstallEngine.Destination(input);
                    var engine = new InstallEngine((p,message) => Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (operation == source && Secondary.IsEnabled && !source.IsCancellationRequested) ShowProgress(p,message);
                    })),source.Token);
                    engine.Install(destination,shortcut);
                });
                Secondary.IsEnabled = false;
                ShowProgress(100,"Installation complete");
                if (motion) await Task.Delay(260);
                Finish(false);
            }
            catch (Exception ex)
            {
                SceneState(0);
                Heading.Text = upgrading ? "Update Plyfinch" : "Install Plyfinch";
                Subtitle.Text = "Choose where to install the app and its components for your Windows account.";
                ProgressPane.Visibility = Visibility.Collapsed;
                Options.Visibility = Primary.Visibility = Visibility.Visible;
                Alert.Text = ex is OperationCanceledException ? "Installation cancelled." :
                    ex is UnauthorizedAccessException ? "You don't have permission to write here. Choose a different folder." : ex.Message;
                Reveal();
            }
            finally
            {
                operation = null;
                source.Dispose();
                Secondary.IsEnabled = Dismiss.IsEnabled = true;
                Primary.Focus();
            }
        }

        void ShowProgress(int value,string text)
        {
            Phase.Text = text;
            Percent.Text = value + "%";
            var pending = new SolidColorBrush(Ink("#9B9CB8"));
            var current = new SolidColorBrush(Ink("#C7B4FF"));
            var done = new SolidColorBrush(Ink("#76E9C2"));
            PrepareLabel.Foreground = value<20?current:done;
            InstallLabel.Foreground = value<20?pending:value<94?current:done;
            FinishLabel.Foreground = value<94?pending:value<100?current:done;
            double width = 664*value/100d;
            double startWidth = Fill.ActualWidth;
            Fill.Width = width;
            Fill.BeginAnimation(WidthProperty, motion && value > 0 ?
                new DoubleAnimation(startWidth,width,TimeSpan.FromMilliseconds(145)) { FillBehavior=FillBehavior.Stop } : null);
        }

        void Finish(bool existing)
        {
            ready = true;
            SceneState(2);
            Heading.Text = existing ? "Plyfinch is already installed" : "Plyfinch is ready";
            Subtitle.Text = "Open the app now or find it later in your Start menu.";
            CompletePanel.Visibility = Visibility.Visible;
            InstalledPath.Text = destination;
            InstalledPath.ToolTip = destination;
            ProgressPane.Visibility = Options.Visibility = Disk.Visibility = Visibility.Collapsed;
            Primary.Visibility = Visibility.Visible;
            Secondary.Content = "Close";
            Footnote.Text = existing ? "Installed on this PC" : "Installation complete";
            SetAction("Open Plyfinch");
            Reveal();
        }

        void SecondaryClick(object sender, RoutedEventArgs args)
        {
            if (operation == null) { Close(); return; }
            Secondary.IsEnabled = false;
            Phase.Text = "Cancelling installation…";
            operation.Cancel();
        }

        void OnKey(object sender,KeyEventArgs args)
        {
            if (args.Key == Key.Escape && operation == null) Close();
        }

        void CloseClick(object sender,RoutedEventArgs args) => Close();
        void OnClosing(object sender,CancelEventArgs args) => args.Cancel = operation != null;
    }
}
