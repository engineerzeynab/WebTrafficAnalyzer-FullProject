
using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace WebTrafficAnalyzer
{
    public class ReportData
    {
        public string ReportName { get; set; } = "";
        public string Total { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public partial class ReportsPage : Page
    {
        private List<ReportData> reportsList = new List<ReportData>();

        public ReportsPage()
        {
            InitializeComponent();
            LoadReports();
        }

        private void LoadReports()
        {
            try
            {
                DatabaseHelper database = new DatabaseHelper();

                string query = @"
                    SELECT
                        'Unique Visitors' AS ReportName,
                        CAST(COUNT(DISTINCT VisitorId) AS NVARCHAR(50)) AS Total,
                        'Total unique tracked visitors' AS Description
                    FROM TrackingSessions

                    UNION ALL

                    SELECT
                        'Total Page Views',
                        CAST(COUNT(*) AS NVARCHAR(50)),
                        'Total tracked page views'
                    FROM TrackingPageViews

                    UNION ALL

                    SELECT
                        'Traffic Sources',
                        CAST(COUNT(DISTINCT Source) AS NVARCHAR(50)),
                        'Different recorded traffic sources'
                    FROM TrackingSessions
                    WHERE Source IS NOT NULL
                      AND LTRIM(RTRIM(Source)) <> ''

                    UNION ALL

                    SELECT
                        'Bounce Rate',
                        CAST(
                            CASE
                                WHEN COUNT(*) = 0 THEN 0
                                ELSE
                                    CAST(SUM(
                                        CASE WHEN PageCount = 1
                                        THEN 1 ELSE 0 END
                                    ) AS FLOAT) * 100 / COUNT(*)
                            END AS NVARCHAR(50)
                        ) + '%',
                        'Percentage of sessions with one page view'
                    FROM
                    (
                        SELECT
                            s.SessionId,
                            COUNT(p.PageViewID) AS PageCount
                        FROM TrackingSessions s
                        LEFT JOIN TrackingPageViews p
                            ON s.SessionId = p.SessionId
                        GROUP BY s.SessionId
                    ) AS SessionStats;
                ";

                DataTable data = database.GetData(query);

                reportsList.Clear();

                foreach (DataRow row in data.Rows)
                {
                    reportsList.Add(new ReportData
                    {
                        ReportName = row["ReportName"].ToString() ?? "",
                        Total = row["Total"].ToString() ?? "",
                        Description = row["Description"].ToString() ?? ""
                    });
                }

                ReportsGrid.ItemsSource = reportsList;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to load tracking reports.\n\n" + ex.Message,
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void ReportSearchTextBox_TextChanged(
            object sender, TextChangedEventArgs e)
        {
            string searchText =
                ReportSearchTextBox.Text.Trim().ToLower();

            var view = CollectionViewSource.GetDefaultView(
                ReportsGrid.ItemsSource
            );

            if (view == null)
                return;

            view.Filter = item =>
            {
                if (item is not ReportData report)
                    return false;

                return report.ReportName.ToLower().Contains(searchText)
                    || report.Total.ToLower().Contains(searchText)
                    || report.Description.ToLower().Contains(searchText);
            };

            view.Refresh();
        }
    }
}
