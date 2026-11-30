using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;

namespace Kindergarten15
{
    public static class DataAccess
    {
        private static string ConnectionString => ConfigurationManager.ConnectionStrings["KindergartenDb"].ConnectionString;
        public static DataTable Query(string sql, params SqlParameter[] parameters)
        {
            using (var connection = new SqlConnection(ConnectionString))
            using (var command = new SqlCommand(sql, connection))
            using (var adapter = new SqlDataAdapter(command))
            {
                if (parameters != null) command.Parameters.AddRange(parameters);
                var table = new DataTable();
                adapter.Fill(table);
                return table;
            }
        }
        public static int Execute(string sql, SqlParameter[] parameters, SqlTransaction transaction = null, SqlConnection connection = null)
        {
            bool ownConnection = connection == null;
            if (ownConnection) connection = new SqlConnection(ConnectionString);
            try
            {
                if (ownConnection) connection.Open();
                using (var command = new SqlCommand(sql, connection, transaction))
                {
                    if (parameters != null) command.Parameters.AddRange(parameters);
                    return command.ExecuteNonQuery();
                }
            }
            finally { if (ownConnection) connection.Dispose(); }
        }
        public static SqlConnection OpenConnection()
        {
            var connection = new SqlConnection(ConnectionString);
            connection.Open();
            return connection;
        }
    }
}
