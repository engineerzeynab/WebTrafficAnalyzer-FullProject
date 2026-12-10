
using Microsoft.Data.SqlClient;
using System.Data;

namespace WebTrafficAnalyzer
{
    public class DatabaseHelper
    {
        private readonly string connectionString =
            @"Server=(localdb)\MSSQLLocalDB;Database=WebTrafficAnalyzerDB;Integrated Security=True;TrustServerCertificate=True;";

        public DataTable GetData(string query)
        {
            DataTable dataTable = new DataTable();

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                using (SqlCommand command = new SqlCommand(query, connection))
                {
                    connection.Open();

                    using (SqlDataAdapter adapter = new SqlDataAdapter(command))
                    {
                        adapter.Fill(dataTable);
                    }
                }
            }

            return dataTable;
        }
    }
}
