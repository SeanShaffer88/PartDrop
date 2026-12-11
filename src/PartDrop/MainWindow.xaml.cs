using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using PartDrop.Services;

namespace PartDrop;

public partial class MainWindow : Window
{
    private PptxInspection? _inspection;
    private Point? _dragStart;
    private bool _isBusy;

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a PowerPoint presentation",
            Filter = "PowerPoint presentation (*.pptx)|*.pptx",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) == true)
        {
            await InspectFileAsync(dialog.FileName);
        }
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            var file = paths.FirstOrDefault(path => string.Equals(Path.GetExtension(path), ".pptx", StringComparison.OrdinalIgnoreCase));
            if (file is null)
            {
                SetStatus("Drop one .pptx PowerPoint file.");
                return;
            }

            await InspectFileAsync(file);
        }

        e.Handled = true;
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async Task InspectFileAsync(string path)
    {
        if (_isBusy)
        {
            return;
        }

        if (!string.Equals(Path.GetExtension(path), ".pptx", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("PartDrop reads .pptx files only in this milestone.");
            return;
        }

        SetBusy(true);
        _inspection = null;
        ImageList.ItemsSource = null;
        FileNameText.Text = Path.GetFileName(path);
        SummaryText.Text = "Reading slide structure and embedded images…";
        EmptyState.Visibility = Visibility.Visible;
        SaveSelectedButton.IsEnabled = false;
        ClearButton.IsEnabled = false;
        SetStatus("Reading the local file. Nothing is uploaded.");

        try
        {
            var result = await Task.Run(() => PptxExtractor.Inspect(path));
            _inspection = result;
            ImageList.ItemsSource = result.Images;
            SummaryText.Text = $"{result.SlideCount} slides · {result.Images.Count} embedded images";
            EmptyState.Visibility = result.Images.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ClearButton.IsEnabled = true;
            SetStatus(result.Images.Count == 0
                ? "No supported embedded images found. Linked images are not fetched."
                : "Select one image to save it, or drag its row to Explorer or an editor.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException or ArgumentException)
        {
            _inspection = null;
            FileNameText.Text = "Could not inspect this file";
            SummaryText.Text = "Use a valid, unencrypted PowerPoint .pptx file.";
            EmptyState.Visibility = Visibility.Visible;
            SetStatus(ex is InvalidDataException ? ex.Message : "PartDrop could not read the presentation. The source was not changed.");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ImageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        SaveSelectedButton.IsEnabled = !_isBusy && ImageList.SelectedItem is MediaImage;
    }

    private void ImageList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(ImageList);
        if (e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        var item = ItemsControl.ContainerFromElement(ImageList, source) as ListViewItem;
        if (item is not null)
        {
            item.IsSelected = true;
            item.Focus();
        }
    }

    private async void ImageList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_isBusy || e.LeftButton != MouseButtonState.Pressed || _dragStart is not Point origin || ImageList.SelectedItem is not MediaImage image || _inspection is null)
        {
            return;
        }

        var current = e.GetPosition(ImageList);
        if (Math.Abs(current.X - origin.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(current.Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        _dragStart = null;
        var sourcePath = _inspection.FilePath;
        SetBusy(true);
        SetStatus("Preparing one exact-byte image and checking SHA-256…");

        try
        {
            var export = await Task.Run(() => PptxExtractor.ExportToTemp(sourcePath, image));
            var files = new StringCollection();
            files.Add(export.FilePath);
            var data = new DataObject();
            data.SetFileDropList(files);
            DragDrop.DoDragDrop(ImageList, data, DragDropEffects.Copy);
            SetStatus($"SHA-256 verified · {export.Sha256} · temporary drag file stays in your Temp folder.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("PartDrop could not prepare that image. The source was not changed.");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void SaveSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_inspection is null || ImageList.SelectedItem is not MediaImage image || _isBusy)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Save the original embedded image",
            FileName = image.SafeFileName,
            DefaultExt = image.Extension,
            AddExtension = true,
            OverwritePrompt = true,
            Filter = $"Original image (*{image.Extension})|*{image.Extension}|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var sourcePath = _inspection.FilePath;
        SetBusy(true);
        SetStatus("Writing one image and checking SHA-256…");
        try
        {
            var export = await Task.Run(() => PptxExtractor.ExportToFile(sourcePath, image, dialog.FileName));
            SetStatus($"Saved {Path.GetFileName(export.FilePath)} · SHA-256 verified: {export.Sha256}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            SetStatus(ex is InvalidOperationException ? ex.Message : "PartDrop could not save that image. The source was not changed.");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        _inspection = null;
        ImageList.ItemsSource = null;
        FileNameText.Text = "No file selected";
        SummaryText.Text = "Drop a PowerPoint file to begin.";
        EmptyState.Visibility = Visibility.Visible;
        SaveSelectedButton.IsEnabled = false;
        ClearButton.IsEnabled = false;
        SetStatus("Source stays unchanged. Linked content and macros are not opened.");
        BrowseButton.Focus();
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        BrowseButton.IsEnabled = !busy;
        ClearButton.IsEnabled = !busy && _inspection is not null;
        SaveSelectedButton.IsEnabled = !busy && ImageList.SelectedItem is MediaImage;
    }

    private void SetStatus(string message) => StatusText.Text = message;
}
