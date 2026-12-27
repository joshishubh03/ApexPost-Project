using System.ComponentModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.ViewModels;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace ApexPost.Branch.Views;

/// <summary>
/// View-only code: creates the ZXing camera view once the ViewModel says the camera may be used (Android, permission
/// granted), keeps the torch in step, and hands each decoded value to the ViewModel's ProcessCommand. All decisions
/// (what a scan means, where to go next) stay in <see cref="ScannerViewModel"/>.
/// </summary>
public partial class ScannerPage : ContentPage
{
    private readonly ScannerViewModel viewModel;
    private CameraBarcodeReaderView? camera;

    public ScannerPage(ScannerViewModel viewModel)
    {
        InitializeComponent();
        this.viewModel = viewModel;
        BindingContext = viewModel;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (viewModel.IsCameraReady && camera is null)
        {
            StartCamera();
        }
    }

    // Release the camera as soon as the page leaves the screen. Waiting for the handler to be cleaned up later
    // leaves the camera busy, and the next scanner page then shows a black preview.
    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        StopCamera();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ScannerViewModel.IsCameraReady) when viewModel.IsCameraReady && camera is null:
                StartCamera();
                break;
            case nameof(ScannerViewModel.IsTorchOn) when camera is not null:
                camera.IsTorchOn = viewModel.IsTorchOn;
                break;
        }
    }

    private void StartCamera()
    {
        camera = new CameraBarcodeReaderView
        {
            Options = new BarcodeReaderOptions
            {
                // QR codes and Code 128, the two formats on an ApexPost label; fewer formats decode faster.
                Formats = BarcodeFormat.QrCode | BarcodeFormat.Code128,
                AutoRotate = true,
                TryHarder = true,
                Multiple = false
            },
            CameraLocation = CameraLocation.Rear
        };
        camera.BarcodesDetected += OnBarcodesDetected;
        CameraHost.Content = camera;
    }

    private void StopCamera()
    {
        if (camera is null)
        {
            return;
        }

        camera.BarcodesDetected -= OnBarcodesDetected;
        camera.IsTorchOn = false;
        CameraHost.Content = null;
        camera.Handler?.DisconnectHandler();
        camera = null;
    }

    // ZXing raises this on a background thread.
    private void OnBarcodesDetected(object? sender, BarcodeDetectionEventArgs e)
    {
        var result = e.Results?.FirstOrDefault();
        if (result is null || string.IsNullOrWhiteSpace(result.Value))
        {
            return;
        }

        var input = new ScanInput(result.Value, result.Format.ToString(), FromCamera: true);
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (viewModel.ProcessCommand.CanExecute(input))
            {
                viewModel.ProcessCommand.Execute(input);
            }
        });
    }
}
