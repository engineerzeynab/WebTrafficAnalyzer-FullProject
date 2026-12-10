
using System;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Navigation;

namespace WebTrafficAnalyzer
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            DateFilterComboBox.SelectedIndex = 1;
            UpdateDashboard("This Week");
        }

        private void DateFilterComboBox_SelectionChanged(
            object sender, SelectionChangedEventArgs e)
        {
            if (DateFilterComboBox.SelectedItem is ComboBoxItem selectedItem)
            {
                string selectedPeriod =
                    selectedItem.Content.ToString() ?? "This Week";

                UpdateDashboard(selectedPeriod);
            }
        }

        private string GetDateCondition(string column, string period)
        {
            switch (period)
            {
                case "Today":
                    return $" AND {column} >= CONVERT(date, GETUTCDATE())";

                case "This Week":
                    return $" AND {column} >= DATEADD(day, -6, CONVERT(date, GETUTCDATE()))";

                case "This Month":
                    return $" AND {column} >= DATEFROMPARTS(YEAR(GETUTCDATE()), MONTH(GETUTCDATE()), 1)";

                default:
                    return "";
            }
        }

        private void UpdateDashboard(string period)
        {
            try
            {
                DatabaseHelper database = new DatabaseHelper();

                string sessionDateCondition =
                    GetDateCondition("StartedAt", period);

                string pageViewDateCondition =
                    GetDateCondition("ViewedAt", period);

                // Unique Visitors
                string visitorsQuery = @"
                    SELECT COUNT(DISTINCT VisitorId) AS TotalVisitors
                    FROM TrackingSessions
                    WHERE 1 = 1
                " + sessionDateCondition;

                DataTable visitorsData =
                    database.GetData(visitorsQuery);

                int visitors = Convert.ToInt32(
                    visitorsData.Rows[0]["TotalVisitors"]
                );

                // Total Page Views
                string pageViewsQuery = @"
                    SELECT COUNT(*) AS TotalPageViews
                    FROM TrackingPageViews
                    WHERE 1 = 1
                " + pageViewDateCondition;

                DataTable pageViewsData =
                    database.GetData(pageViewsQuery);

                int pageViews = Convert.ToInt32(
                    pageViewsData.Rows[0]["TotalPageViews"]
                );

                // Bounce Rate
                string bounceQuery = @"
                    SELECT
                        COUNT(*) AS TotalSessions,
                        ISNULL(SUM(
                            CASE WHEN PageCount = 1
                            THEN 1 ELSE 0 END
                        ), 0) AS BouncedSessions
                    FROM
                    (
                        SELECT
                            s.SessionId,
                            COUNT(p.PageViewID) AS PageCount
                        FROM TrackingSessions s
                        LEFT JOIN TrackingPageViews p
                            ON s.SessionId = p.SessionId
                        WHERE 1 = 1
                " + sessionDateCondition + @"
                        GROUP BY s.SessionId
                    ) AS SessionStats";

                DataTable bounceData =
                    database.GetData(bounceQuery);

                int totalSessions = Convert.ToInt32(
                    bounceData.Rows[0]["TotalSessions"]
                );

                int bouncedSessions = Convert.ToInt32(
                    bounceData.Rows[0]["BouncedSessions"]
                );

                double bounceRate = totalSessions > 0
                    ? bouncedSessions * 100.0 / totalSessions
                    : 0;

                // Update dashboard cards
                VisitorsValueText.Text = visitors.ToString("N0");
                PageViewsValueText.Text = pageViews.ToString("N0");
                BounceRateValueText.Text = bounceRate.ToString("0.0") + "%";

                // Update weekly chart
                LoadWeeklyChart(database);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to update dashboard from tracking database.\n\n"
                    + ex.Message,
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void LoadWeeklyChart(DatabaseHelper database)
        {
            string query = @"
                SELECT
                    CONVERT(date, StartedAt) AS VisitDay,
                    COUNT(DISTINCT VisitorId) AS DailyVisitors
                FROM TrackingSessions
                WHERE StartedAt >= DATEADD(
                    day, -6, CONVERT(date, GETUTCDATE())
                )
                AND StartedAt < DATEADD(
                    day, 1, CONVERT(date, GETUTCDATE())
                )
                GROUP BY CONVERT(date, StartedAt)
                ORDER BY VisitDay
            ";

            DataTable data = database.GetData(query);

            int[] dailyVisitors = new int[7];

            DateTime today = DateTime.UtcNow.Date;
            DateTime firstDay = today.AddDays(-6);

            foreach (DataRow row in data.Rows)
            {
                DateTime visitDate =
                    Convert.ToDateTime(row["VisitDay"]).Date;

                int index = (visitDate - firstDay).Days;

                if (index >= 0 && index < 7)
                {
                    dailyVisitors[index] =
                        Convert.ToInt32(row["DailyVisitors"]);
                }
            }

            int maximum = 0;

            foreach (int count in dailyVisitors)
            {
                if (count > maximum)
                    maximum = count;
            }

            double[] heights = new double[7];

            for (int i = 0; i < dailyVisitors.Length; i++)
            {
                heights[i] = maximum > 0
                    ? Math.Max(10, dailyVisitors[i] * 150.0 / maximum)
                    : 0;
            }

            // Chart bars are Monday to Sunday.
            int mondayIndex =
                ((int)firstDay.DayOfWeek + 6) % 7;

            double[] weekHeights = new double[7];

            for (int i = 0; i < 7; i++)
            {
                int index = (mondayIndex + i) % 7;
                weekHeights[index] = heights[i];
            }

            MondayBar.Height = weekHeights[0];
            TuesdayBar.Height = weekHeights[1];
            WednesdayBar.Height = weekHeights[2];
            ThursdayBar.Height = weekHeights[3];
            FridayBar.Height = weekHeights[4];
            SaturdayBar.Height = weekHeights[5];
            SundayBar.Height = weekHeights[6];
        }

        private void VisitorsButton_Click(object sender, RoutedEventArgs e)
        {
            Window visitorsWindow = new Window
            {
                Title = "Visitors - Web Traffic Analyzer",
                Height = 650,
                Width = 1000,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = new SolidColorBrush(Color.FromRgb(245, 247, 250)),
                Content = new Frame
                {
                    NavigationUIVisibility = NavigationUIVisibility.Hidden,
                    Content = new VisitorsPage()
                }
            };

            visitorsWindow.Show();
        }

        private void PageViewsButton_Click(object sender, RoutedEventArgs e)
        {
            Window pageViewsWindow = new Window
            {
                Title = "Page Views - Web Traffic Analyzer",
                Height = 650,
                Width = 1000,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = new SolidColorBrush(Color.FromRgb(245, 247, 250)),
                Content = new Frame
                {
                    NavigationUIVisibility = NavigationUIVisibility.Hidden,
                    Content = new PageViewsPage()
                }
            };

            pageViewsWindow.Show();
        }

        private void TrafficSourcesButton_Click(object sender, RoutedEventArgs e)
        {
            Window trafficSourcesWindow = new Window
            {
                Title = "Traffic Sources - Web Traffic Analyzer",
                Height = 650,
                Width = 1000,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = new SolidColorBrush(Color.FromRgb(245, 247, 250)),
                Content = new Frame
                {
                    NavigationUIVisibility = NavigationUIVisibility.Hidden,
                    Content = new TrafficSourcesPage()
                }
            };

            trafficSourcesWindow.Show();
        }

        private void ReportsButton_Click(object sender, RoutedEventArgs e)
        {
            Window reportsWindow = new Window
            {
                Title = "Reports - Web Traffic Analyzer",
                Height = 650,
                Width = 1000,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = new SolidColorBrush(Color.FromRgb(245, 247, 250)),
                Content = new Frame
                {
                    NavigationUIVisibility = NavigationUIVisibility.Hidden,
                    Content = new ReportsPage()
                }
            };

            reportsWindow.Show();
        }
    }
}
