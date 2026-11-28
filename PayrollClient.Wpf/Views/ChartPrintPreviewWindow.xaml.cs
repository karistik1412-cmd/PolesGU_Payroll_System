using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Xps;
using System.Windows.Xps.Packaging;
using PayrollClient.Services;
using Localization = PayrollClient.Services.Localization; // снимает конфликт с System.Windows.Localization

namespace PayrollClient.Views
{
    // Предпросмотр печати графиков: пользователь видит лист до отправки на принтер.
    // Печать идёт через системный диалог, поэтому доступны все принтеры,
    // включая «Microsoft Print to PDF» — так можно сохранить графики в PDF.
    public partial class ChartPrintPreviewWindow : Window
    {
        private readonly FixedDocument _document;
        private XpsDocument _xps;

        public ChartPrintPreviewWindow(FixedDocument document)
        {
            InitializeComponent();
            _document = document;

            Title = Localization.T("chart.printPreview");
            lblHint.Text = Localization.T("chart.printHint");
            btnCancel.Content = Localization.T("common.close");
            btnPrint.Content = Localization.T("chart.printNow");

            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // DocumentViewer показывает XPS-последовательность
                _xps = CreateXpsPackage();
                if (_xps == null) return;

                XpsDocumentWriter writer = XpsDocument.CreateXpsDocumentWriter(_xps);
                writer.Write(_document.DocumentPaginator);

                preview.Document = _xps.GetFixedDocumentSequence();
            }
            catch (System.Exception)
            {
                // Если предпросмотр недоступен, остаётся кнопка «Печать»
            }
        }

        private XpsDocument CreateXpsPackage()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "PolesGU_preview_" + System.Guid.NewGuid().ToString("N") + ".xps");
            return XpsDocumentFactory.Create(path);
        }

        private void OnPrintClick(object sender, RoutedEventArgs e)
        {
            PrintDialog dialog = new PrintDialog();
            if (dialog.ShowDialog() != true) return;

            // Лист подгоняется под область печати выбранного принтера
            if (dialog.PrintableAreaWidth > 0 && dialog.PrintableAreaHeight > 0)
            {
                _document.DocumentPaginator.PageSize = new Size(dialog.PrintableAreaWidth,
                                                                dialog.PrintableAreaHeight);
            }

            dialog.PrintDocument(_document.DocumentPaginator, Localization.T("chart.printTitle"));
            DialogResult = true;
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }

    // Вспомогательное: временный XPS-пакет для предпросмотра
    internal static class XpsDocumentFactory
    {
        public static XpsDocument Create(string path)
        {
            try
            {
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
                return XpsDocument.Create(path, System.IO.FileAccess.ReadWrite);
            }
            catch (System.Exception)
            {
                return null;
            }
        }
    }
}
