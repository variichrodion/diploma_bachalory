// Здесь представлены примеры запросов в рамках C# 
// посредством библиотеки System.Data.SQLite
// из файла ApplicationContext.cs

// 1. Получение ID пользователя по логину
// 2. Отметка в таблице о завершении очередной лекции пользователем
// 3. Открытие доступа к следующему разделу курса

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
    // 1. Получение ID пользователя по логину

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

    // 2. Отметка в таблице о завершении очередной лекции пользователем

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

    // 3. Открытие доступа к следующему разделу курса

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
}

