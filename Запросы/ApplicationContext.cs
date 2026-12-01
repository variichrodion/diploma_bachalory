using EduPlatform.Helpers;
using EduPlatform.Models;
using Microsoft.VisualBasic.ApplicationServices;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EduPlatform
{
    public class ApplicationContext
    {
        const string DBNAME = "edu.db";
        private readonly string dbPath;
        public string DbPath => dbPath;
        private readonly string connectionString;
        private readonly CloudSyncService syncService = new CloudSyncService();
        public ApplicationContext()
        {
            dbPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, DBNAME);
            connectionString = $"Data Source={dbPath};Version=3; Journal Mode=Wal;";
        }
        public static string GetHash(string input)
        {
            using (SHA256 sha256Hash = SHA256.Create())
            {
                byte[] bytes = sha256Hash.ComputeHash(Encoding.UTF8.GetBytes(input));
                StringBuilder builder = new StringBuilder();
                foreach (var b in bytes) builder.Append(b.ToString("x2"));
                return builder.ToString();
            }
        }
        public int ExecuteNonQuery(string query, SQLiteParameter[] parameters = null!)
        {
            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();
                using (var command = new SQLiteCommand(query, connection))
                {
                    if (parameters != null)
                    {
                        command.Parameters.AddRange(parameters);
                    }
                    return command.ExecuteNonQuery();
                }
            }
        }
        public DataTable ExecuteQuery(string query, SQLiteParameter[] parameters = null!)
        {
            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();
                using (var command = new SQLiteCommand(query, connection))
                {
                    if (parameters != null)
                    {
                        command.Parameters.AddRange(parameters);
                    }

                    DataTable dt = new DataTable();
                    using (var reader = command.ExecuteReader())
                    {
                        dt.Load(reader);
                    }
                    return dt;
                }
            }
        }
        public User? AuthenticateUser(string login, string password)
        {
            string hashedPassword = GetHash(password);
            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();
                string sql = "SELECT * FROM Users WHERE login = @login AND pass = @pass";
                using (var cmd = new SQLiteCommand(sql, connection))
                {
                    cmd.Parameters.AddWithValue("@login", login);
                    cmd.Parameters.AddWithValue("@pass", hashedPassword);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return new User
                            {
                                id = Convert.ToInt32(reader["id"]),
                                login = reader["login"].ToString() ?? "",
                                surname = reader["surname"].ToString() ?? "",
                                firstname = reader["firstname"].ToString() ?? "",
                                patronymic = reader["patronymic"].ToString() ?? "",
                                email = reader["email"].ToString() ?? "",
                                phone = reader["phone"].ToString() ?? "",
                                role = reader["role"].ToString() ?? "student",
                                reg_data = reader["reg_data"].ToString() ?? ""
                            };
                        }
                    }
                }
            }
            return null;
        }
        public void LoadUserSession(User user)
        {
            var materials = GetCourseMaterials(user.id);
            SessionContext.Initialize(user, materials);
        }

        public List<Lecture> GetCourseMaterials(int userId)
        {
            var lectures = new List<Lecture>();

            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();

                // 1. Загрузка лекций и их статуса
                string sqlLec = @"
                    SELECT l.*, IFNULL(up.status, 'locked') as current_status 
                    FROM Lectures l
                    LEFT JOIN UserProgress up ON l.id = up.lecture_id AND up.user_id = @uid";

                using (var cmd = new SQLiteCommand(sqlLec, connection))
                {
                    cmd.Parameters.AddWithValue("@uid", userId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            lectures.Add(new Lecture
                            {
                                id = Convert.ToInt32(reader["id"]),
                                title = reader["title"].ToString() ?? "",
                                path = reader["path"].ToString() ?? "",
                                Status = reader["current_status"].ToString() ?? "locked"
                            });
                        }
                    }
                }

                // 2. Загрузка задач для каждой лекции
                foreach (var lec in lectures)
                {
                    string sqlTask = @"
                        SELECT t.*, IFNULL(up.status, 'locked') as current_status 
                        FROM Tasks t
                        LEFT JOIN UserProgress up ON t.id = up.task_id AND up.user_id = @uid
                        WHERE t.lecture_id = @lid";

                    using (var cmd = new SQLiteCommand(sqlTask, connection))
                    {
                        cmd.Parameters.AddWithValue("@uid", userId);
                        cmd.Parameters.AddWithValue("@lid", lec.id);
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                var task = new UnitTask
                                {
                                    id = Convert.ToInt32(reader["id"]),
                                    lecture_id = lec.id,
                                    type = reader["type"].ToString() ?? "auto",
                                    path = reader["path"].ToString() ?? "",
                                    tests_path = reader["tests_path"].ToString() ?? "",
                                    Status = reader["current_status"].ToString() ?? "locked"
                                };
                                
                                EnrichTaskFromJson(task);
                                lec.tasks.Add(task);
                            }
                        }
                    }
                }
            }
            return lectures;
        }

        private void EnrichTaskFromJson(UnitTask task)
        {
            try
            {
                
                string fullPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, task.path);
                if (File.Exists(fullPath))
                {
                    string jsonContent = File.ReadAllText(fullPath);
                    using (JsonDocument doc = JsonDocument.Parse(jsonContent))
                    {
                        var root = doc.RootElement;
                        task.title = root.GetProperty("Title").GetString() ?? "Без названия";
                        task.description = root.GetProperty("Description").GetString() ?? "";
                    }
                }             
            }
            catch { /* Файл не найден или поврежден — оставляем поля пустыми */ }
        }
        public int GetUserId(string login)
        {
            int userId = -1;
            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();
                string sql = "SELECT id FROM Users WHERE login = @login LIMIT 1";

                using (var command = new SQLiteCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("@login", login);
                    var result = command.ExecuteScalar();
                    if (result != null && result != DBNull.Value)
                    {
                        userId = Convert.ToInt32(result);
                    }
                }
            }
            return userId;
        }
        public void SetLectureCompleted(int userId, int lectureId)
        {
            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        string sqlLec = @"INSERT INTO UserProgress (user_id, lecture_id, status) 
                                VALUES (@uid, @lid, 'completed')
                                ON CONFLICT(user_id, lecture_id) DO UPDATE SET status = 'completed';";

                        using (var cmd = new SQLiteCommand(sqlLec, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@uid", userId);
                            cmd.Parameters.AddWithValue("@lid", lectureId);
                            cmd.ExecuteNonQuery();
                        }
                        UnlockTasksForLecture(connection, transaction, userId, lectureId);

                        transaction.Commit();
                        syncService.SyncInBackground(this.dbPath);
                    }
                    catch (Exception ex)
                    {
                        transaction.Rollback();
                        throw new Exception("Ошибка при завершении лекции: " + ex.Message);
                    }
                }
            }
        }
        public void SetTaskCompleted(int userId, int taskId, int attempts)
        {
            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        string sqlTask = @"
                            INSERT INTO UserProgress (user_id, task_id, status, attempts_count) 
                            VALUES (@uid, @tid, 'completed', @att)
                            ON CONFLICT(user_id, task_id) 
                            DO UPDATE SET 
                            status = 'completed',
                            attempts_count = excluded.attempts_count;";
                        Console.WriteLine($"{userId}, {taskId}, {attempts}");
                        using (var cmd = new SQLiteCommand(sqlTask, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@uid", userId);
                            cmd.Parameters.AddWithValue("@tid", taskId);
                            cmd.Parameters.AddWithValue("@att", attempts);
                            cmd.ExecuteNonQuery();
                        }
                        UnlockNextChapter(connection, transaction, userId, taskId);
                        transaction.Commit();
                        syncService.SyncInBackground(this.dbPath);
                    }
                    catch (Exception ex)
                    {
                        transaction.Rollback();
                        throw new Exception("Ошибка при завершении задачи: " + ex.Message);
                    }
                }
            }
        }
        public void UpdateTaskAttempts(int userId, int taskId, int sessionAttempts)
        {
            if (sessionAttempts <= 0) return;
            string sql = @"
                INSERT INTO UserProgress (user_id, task_id, status, attempts_count) 
                VALUES (@uid, @tid, 'opened', @att)
                ON CONFLICT(user_id, task_id) 
                DO UPDATE SET attempts_count = UserProgress.attempts_count + excluded.attempts_count;";

            SQLiteParameter[] parameters = {
                new SQLiteParameter("@uid", userId),
                new SQLiteParameter("@tid", taskId),
                new SQLiteParameter("@att", sessionAttempts)
            };

            ExecuteNonQuery(sql, parameters);
        }

        private void UnlockTasksForLecture(SQLiteConnection conn, SQLiteTransaction trans, int userId, int lectureId)
        {
            string sql = @"INSERT INTO UserProgress (user_id, task_id, status)
                   SELECT @uid, id, 'opened' FROM Tasks WHERE lecture_id = @iid
                   ON CONFLICT(user_id, task_id) 
                   DO UPDATE SET status = 'opened' WHERE status = 'locked';";

            using (var cmd = new SQLiteCommand(sql, conn, trans))
            {
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@iid", lectureId);
                cmd.ExecuteNonQuery();
            }
        }
        private void UnlockNextChapter(SQLiteConnection conn, SQLiteTransaction trans, int userId, int itemId)
        {
            string sqlGetLec = "SELECT lecture_id FROM Tasks WHERE id = @tid";
            int currentLecId;
            using (var cmd = new SQLiteCommand(sqlGetLec, conn, trans))
            {
                cmd.Parameters.AddWithValue("@tid", itemId);
                var res = cmd.ExecuteScalar();
                if (res == null || res == DBNull.Value) return;
                currentLecId = Convert.ToInt32(res);
            }
            string sqlCheck = @"
                SELECT COUNT(*) FROM Tasks 
                WHERE lecture_id = @lid AND id NOT IN (
                    SELECT task_id FROM UserProgress 
                    WHERE user_id = @uid AND status = 'completed'
                )";

            using (var cmd = new SQLiteCommand(sqlCheck, conn, trans))
            {
                cmd.Parameters.AddWithValue("@lid", currentLecId);
                cmd.Parameters.AddWithValue("@uid", userId);
                int remaining = Convert.ToInt32(cmd.ExecuteScalar());

                if (remaining == 0)
                {
                    string sqlMarkLec = @"INSERT INTO UserProgress (user_id, lecture_id, status) 
                                  VALUES (@uid, @lid, 'completed')
                                  ON CONFLICT(user_id, lecture_id) DO UPDATE SET status = 'completed';";
                    using (var cmdLec = new SQLiteCommand(sqlMarkLec, conn, trans))
                    {
                        cmdLec.Parameters.AddWithValue("@uid", userId);
                        cmdLec.Parameters.AddWithValue("@lid", currentLecId);
                        cmdLec.ExecuteNonQuery();
                    }
                    UnlockNextLecture(conn, trans, userId, currentLecId);
                }
            }
        }
        private void UnlockNextLecture(SQLiteConnection conn, SQLiteTransaction trans, int userId, int currentLectureId)
        {
            string sqlNextLec = "SELECT id FROM Lectures WHERE id > @iid ORDER BY id LIMIT 1";
            using (var cmd = new SQLiteCommand(sqlNextLec, conn, trans))
            {
                cmd.Parameters.AddWithValue("@iid", currentLectureId);
                var res = cmd.ExecuteScalar();
                if (res != null)
                {
                    int nextLecId = Convert.ToInt32(res);
                    string sql = @"INSERT INTO UserProgress (user_id, lecture_id, status) 
                                   VALUES (@uid, @nextId, 'opened')
                                   ON CONFLICT(user_id, lecture_id) DO NOTHING;";

                    using (var unlockCmd = new SQLiteCommand(sql, conn, trans))
                    {
                        unlockCmd.Parameters.AddWithValue("@uid", userId);
                        unlockCmd.Parameters.AddWithValue("@nextId", nextLecId);
                        unlockCmd.ExecuteNonQuery();
                    }
                }
            }
        }
        public List<User> GetAssignedTeachers(int studentId)
        {
            var teachers = new List<User>();
            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();
                string sql = @"SELECT U.* FROM Users U
                       JOIN StudentTeacher ST ON U.id = ST.teacher_id
                       WHERE ST.student_id = @sid";

                using (var cmd = new SQLiteCommand(sql, connection))
                {
                    cmd.Parameters.AddWithValue("@sid", studentId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            teachers.Add(new User
                            {
                                id = reader.GetInt32(0),
                                surname = reader.GetString(3),
                                firstname = reader.GetString(4),
                                patronymic = reader.GetString(5),
                                role = reader.GetString(8)
                            });
                        }
                    }
                }
            }
            return teachers;
        }
        public List<Message> GetChatHistory(int userId, int teacherId)
        {
            var messages = new List<Message>();
            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();
                string sql = @"SELECT * FROM Messages 
                       WHERE (sender_id = @u AND receiver_id = @t) 
                       OR (sender_id = @t AND receiver_id = @u) 
                       ORDER BY timestamp ASC";

                using (var cmd = new SQLiteCommand(sql, connection))
                {
                    cmd.Parameters.AddWithValue("@u", userId);
                    cmd.Parameters.AddWithValue("@t", teacherId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            messages.Add(new Message
                            {
                                Id = reader.GetInt32(0),
                                SenderId = reader.GetInt32(reader.GetOrdinal("sender_id")),
                                Content = reader.GetString(3),
                                Timestamp = reader.GetDateTime(4),
                                IsRead = reader.GetInt32(5) == 1
                            });
                        }
                    }
                }
            }
            return messages;
        }
        public void SendMessage(int senderId, int receiverId, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            try
            {
                using (var connection = new SQLiteConnection(connectionString))
                {
                    connection.Open();
                    string sql = @"INSERT INTO Messages (sender_id, receiver_id, content) 
                           VALUES (@sender, @receiver, @content)";

                    using (var cmd = new SQLiteCommand(sql, connection))
                    {
                        cmd.Parameters.AddWithValue("@sender", senderId);
                        cmd.Parameters.AddWithValue("@receiver", receiverId);
                        cmd.Parameters.AddWithValue("@content", text);

                        cmd.ExecuteNonQuery();
                    }
                }
                syncService?.SyncInBackground(this.dbPath);
            }
            catch (Exception ex)
            {
                DialogService.Show("Ошибка", $"Ошибка при сохранении сообщения: {ex.Message}", "ОK");
                throw;
            }
        }
        public void MarkMessagesAsRead(int userId, int teacherId)
        {
            using (var connection = new SQLiteConnection(connectionString))
            {
                connection.Open();
                // Меняем статус только для ВХОДЯЩИХ сообщений (где отправитель - препод)
                string sql = "UPDATE Messages SET is_read = 1 WHERE sender_id = @t AND receiver_id = @u AND is_read = 0";

                using (var cmd = new SQLiteCommand(sql, connection))
                {
                    cmd.Parameters.AddWithValue("@u", userId);
                    cmd.Parameters.AddWithValue("@t", teacherId);
                    cmd.ExecuteNonQuery();
                }
            }
        }
    }
}
