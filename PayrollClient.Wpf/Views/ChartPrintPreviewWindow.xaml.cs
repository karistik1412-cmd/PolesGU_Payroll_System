using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using PayrollClient.Services;
using Localization = PayrollClient.Services.Localization; // снимает конфликт с System.Windows.Localization

namespace PayrollClient.Views
{
    // Предпросмотр печати графиков: пользователь видит лист до отправки на принтер.
    // Печать идёт через системный диалог, поэтому доступны все принтеры,
    // включая «Microsoft Print to PDF» — так графики сохраняются в PDF.
    public partial class ChartPrintPreviewWindow : Window
    {
        private readonly FixedDocument _document;
        private readonly DocumentViewer _viewer;

        public ChartPrintPreviewWindow(FixedDocument document)
        {
            InitializeComponent();
            _document = document;

            Title = Localization.T("chart.printPreview");
            lblHint.Text = Localization.T("chart.printHint");
            btnCancel.Content = Localization.T("common.close");
            btnPrint.Content = Localization.T("chart.printNow");

            // DocumentViewer создаётся в коде, а не в XAML: у него есть
            // собственные панели инструментов (масштаб, поиск по документу,
            // разметка страниц), и кнопка «Поиск» только мешала — ничего
            // не находила. Здесь он собран «чистым»: без панели инструментов.
            _viewer = new DocumentViewer
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = System.Windows.Media.Brushes.White
            };
            viewerHost.Child = _viewer;

            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_document != null) _viewer.Document = _document;

            // Кнопка «показать весь лист» + масштаб под окно
            Dispatcher.BeginInvoke(new Action(FitWholePage),
                System.Windows.Threading.DispatcherPriority.Loaded);
        }

        // Показывает лист целиком: DocumentViewer по умолчанию увеличивает
        // документ до ширины окна, и на экран попадает только часть страницы.
        private void FitWholePage()
        {
            try
            {
                if (_document == null) return;

                double availableWidth = _viewer.ActualWidth;
                double availableHeight = _viewer.ActualHeight;
                if (availableWidth <= 0 || availableHeight <= 0) return;

                Size page = _document.DocumentPaginator.PageSize;
                if (page.Width <= 0 || page.Height <= 0) return;

                // Небольшой отступ, чтобы лист не упирался в края
                double scale = Math.Min(availableWidth / page.Width, availableHeight / page.Height);
                scale = Math.Min(scale * 0.94, 1.0);
                if (scale <= 0) return;

                _viewer.Zoom = scale * 100.0;
            }
            catch (Exception)
            {
                // Масштаб — вспомогательная функция: если не удалось, остаётся
                // обычный режим просмотра с полосами прокрутки.
            }
        }

        private void OnPrintClick(object sender, RoutedEventArgs e)
        {
            if (_document == null) return;

            PrintDialog dialog = new PrintDialog();
            if (dialog.ShowDialog() != true) return;

            try
            {
                // Лист A4 печатается в масштабе 1:1. Поля в документе уже учтены,
                // поэтому содержимое не обрезается краями принтера.
                dialog.PrintDocument(_document.DocumentPaginator, Localization.T("chart.printTitle"));
                DialogResult = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(Localization.T("common.error") + "\n" + ex.Message,
                    Localization.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
