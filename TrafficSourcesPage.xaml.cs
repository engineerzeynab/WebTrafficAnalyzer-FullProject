
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace WebTrafficAnalyzer
{
    public class TrafficSourceData
    {
        public string Source { get; set; } = "";
        public int Visitors { get; set; }
        public string Percentage { get; set; } = "";
    }

    public partial class TrafficSourcesPage : Page
    {
        private List<TrafficSourceData> trafficSourcesList =
            new List<TrafficSourceData>();

        public TrafficSourcesPage()
        {
            InitializeComponent();
            LoadTrafficSources();
        }

        private void LoadTrafficSources()
        {
            try
            {
                DatabaseHelper database = new DatabaseHelper();

                string query = @"
                    SELECT
                        CASE
                            WHEN Source IS NULL OR LTRIM(RTRIM(Source)) = ''
                                THEN 'Direct'
                            ELSE Source
                        END AS Source,
                        COUNT(DISTINCT VisitorId) AS Visitors
                    FROM TrackingSessions
                    GROUP BY
                        CASE
                            WHEN Source IS NULL OR LTRIM(RTRIM(Source)) = ''
                                THEN 'Direct'
                            ELSE Source
                        END
                    ORDER BY Visitors DESC;
                ";

                DataTable data = database.GetData(query);

                trafficSourcesList.Clear();

                int totalVisitors = 0;

                foreach (DataRow row in data.Rows)
                {
                    totalVisitors += Convert.ToInt32(row["Visitors"]);
                }

                foreach (DataRow row in data.Rows)
                {
                    int visitors = Convert.ToInt32(row["Visitors"]);

                    double percentage = totalVisitors > 0
                        ? visitors * 100.0 / totalVisitors
                        : 0;

                    trafficSourcesList.Add(new TrafficSourceData
                    {
                        Source = row["Source"].ToString() ?? "Other",
                        Visitors = visitors,
                        Percentage = percentage.ToString("0.0") + "%"
                    });
                }

                TrafficSourcesGrid.ItemsSource = trafficSourcesList;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to load tracked traffic sources.\n\n" + ex.Message,
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void SourceSearchTextBox_TextChanged(
            object sender, TextChangedEventArgs e)
        {
            string searchText =
                SourceSearchTextBox.Text.Trim().ToLower();

            var view = CollectionViewSource.GetDefaultView(
                TrafficSourcesGrid.ItemsSource
            );

            if (view == null)
                return;

            view.Filter = item =>
            {
                if (item is not TrafficSourceData source)
                    return false;

                return source.Source.ToLower().Contains(searchText);
            };

            view.Refresh();
        }
    }
}
