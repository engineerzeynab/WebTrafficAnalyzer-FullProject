
using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace WebTrafficAnalyzer
{
    public class PageViewData
    {
        public string PageURL { get; set; } = "";
        public string PageTitle { get; set; } = "";
        public int Views { get; set; }
    }

    public partial class PageViewsPage : Page
    {
        private List<PageViewData> pageViewsList = new List<PageViewData>();

        public PageViewsPage()
        {
            InitializeComponent();
            LoadPageViews();
        }

        private void LoadPageViews()
        {
            try
            {
                DatabaseHelper database = new DatabaseHelper();

                string query = @"
                    SELECT
                        PageURL,
                        MAX(ISNULL(PageTitle, '')) AS PageTitle,
                        COUNT(*) AS Views
                    FROM TrackingPageViews
                    GROUP BY PageURL
                    ORDER BY Views DESC;
                ";

                DataTable data = database.GetData(query);

                pageViewsList.Clear();

                foreach (DataRow row in data.Rows)
                {
                    pageViewsList.Add(new PageViewData
                    {
                        PageURL = row["PageURL"].ToString() ?? "",
                        PageTitle = row["PageTitle"].ToString() ?? "",
                        Views = Convert.ToInt32(row["Views"])
                    });
                }

                PageViewsGrid.ItemsSource = pageViewsList;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to load tracked page views.\n\n" + ex.Message,
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void PageSearchTextBox_TextChanged(
            object sender, TextChangedEventArgs e)
        {
            string searchText =
                PageSearchTextBox.Text.Trim().ToLower();

            var view = CollectionViewSource.GetDefaultView(
                PageViewsGrid.ItemsSource
            );

            if (view == null)
                return;

            view.Filter = item =>
            {
                if (item is not PageViewData page)
                    return false;

                return page.PageURL.ToLower().Contains(searchText)
                    || page.PageTitle.ToLower().Contains(searchText);
            };

            view.Refresh();
        }
    }
}
