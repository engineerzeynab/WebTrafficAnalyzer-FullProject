
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace WebTrafficAnalyzer
{
    public partial class VisitorsPage : Page
    {
        private List<VisitorData> visitorsList = new List<VisitorData>();

        public VisitorsPage()
        {
            InitializeComponent();
            LoadVisitors();
        }

        private void LoadVisitors()
        {
            try
            {
                DatabaseHelper database = new DatabaseHelper();

                string query = @"
                    SELECT
                        VisitorId,
                        ISNULL(MAX(IPAddress), 'Unknown') AS IPAddress,
                        ISNULL(MAX(Device), 'Unknown') AS Device,
                        ISNULL(MAX(Browser), 'Unknown') AS Browser,
                        COUNT(DISTINCT SessionId) AS Visits
                    FROM TrackingSessions
                    GROUP BY VisitorId
                    ORDER BY Visits DESC;
                ";

                DataTable data = database.GetData(query);

                visitorsList.Clear();

                foreach (DataRow row in data.Rows)
                {
                    visitorsList.Add(new VisitorData
                    {
                        VisitorID = row["VisitorId"].ToString() ?? "",
                        IPAddress = row["IPAddress"].ToString() ?? "Unknown",
                        Location = "Not available",
                        Device = row["Device"].ToString() ?? "Unknown",
                        Browser = row["Browser"].ToString() ?? "Unknown",
                        Visits = Convert.ToInt32(row["Visits"])
                    });
                }

                // Summary cards
                int totalVisitors = visitorsList.Count;

                int newVisitors = visitorsList.Count(v => v.Visits == 1);

                int returningVisitors = visitorsList.Count(v => v.Visits > 1);

                TotalVisitorsText.Text = totalVisitors.ToString();
                NewVisitorsText.Text = newVisitors.ToString();
                ReturningVisitorsText.Text = returningVisitors.ToString();

                VisitorsGrid.ItemsSource = visitorsList;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to load tracked visitors.\n\n" + ex.Message,
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void SearchTextBox_TextChanged(
            object sender, TextChangedEventArgs e)
        {
            string searchText = SearchTextBox.Text.Trim().ToLower();

            var view = CollectionViewSource.GetDefaultView(
                VisitorsGrid.ItemsSource
            );

            if (view == null)
                return;

            view.Filter = item =>
            {
                if (item is not VisitorData visitor)
                    return false;

                return visitor.VisitorID.ToLower().Contains(searchText)
                    || visitor.IPAddress.ToLower().Contains(searchText)
                    || visitor.Location.ToLower().Contains(searchText)
                    || visitor.Device.ToLower().Contains(searchText)
                    || visitor.Browser.ToLower().Contains(searchText);
            };

            view.Refresh();
        }
    }
}
