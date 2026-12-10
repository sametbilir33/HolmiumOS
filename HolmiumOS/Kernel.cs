/*
 * HolmiumOS - A custom operating system project based on CosmosOS
 *
 * Copyright (C) 2026 Samet Bilir
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.
 */

using System;
using System.IO;
using Cosmos.Kernel.System.Input;
using Cosmos.Kernel.System.Input.Layouts;
using Cosmos.Kernel.System.Timers;
using HolmiumOS.Network;
using HolmiumOS.Storage;
using Sys = Cosmos.Kernel.System;

namespace HolmiumOS
{
    public class Kernel : Sys.Kernel
    {
        public static readonly string OSVERSION = "0.4-beta";

        protected override void BeforeRun()
        {
            if (!StorageManager.Initialize())
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("HolmiumOS baslatilamadi.");
                Console.ResetColor();
                HaltSystem();
                return;
            }

            InitializeSystem();
            ConfigureKeyboardLayout();
            NetworkManager.Init();

            try
            {
                GUI.Init.Start(StorageManager.IsLiveMode);
            }
            catch (Exception ex)
            {
                Console.ResetColor();
                Console.Clear();
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("GUI baslatilirken hata olustu:");
                Console.WriteLine("Hata: " + ex.GetType().Name);
                Console.WriteLine("Mesaj: " + ex.Message);
                Console.ResetColor();
                HaltSystem();
            }
        }

        private void InitializeSystem()
        {
            Directory.CreateDirectory("/mnt/bin");
            Directory.CreateDirectory("/mnt/boot");
            Directory.CreateDirectory("/mnt/dev");
            Directory.CreateDirectory("/mnt/etc");
            Directory.CreateDirectory("/mnt/home");
            Directory.CreateDirectory("/mnt/root");
            Directory.CreateDirectory("/mnt/system");
            Directory.CreateDirectory("/mnt/tmp");

            if (!File.Exists("/mnt/dev/null")) File.Create("/mnt/dev/null").Dispose();
            if (!File.Exists("/mnt/dev/zero")) File.Create("/mnt/dev/zero").Dispose();
            if (!File.Exists("/mnt/dev/random")) File.Create("/mnt/dev/random").Dispose();
        }

        private static void ConfigureKeyboardLayout()
        {
            string layout = "tr";
            string layoutPath = "/mnt/etc/keyboard-layout";

            if (File.Exists(layoutPath))
            {
                try
                {
                    layout = File.ReadAllText(layoutPath).Trim().ToLowerInvariant();
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Klavye duzeni okunamadi: " + ex.Message);
                }
            }

            switch (layout)
            {
                case "us":
                    KeyboardManager.SetLayout(new USStandardLayout());
                    break;
                case "fr":
                    KeyboardManager.SetLayout(new FRStandardLayout());
                    break;
                case "de":
                    KeyboardManager.SetLayout(new DEStandardLayout());
                    break;
                case "es":
                    KeyboardManager.SetLayout(new ESStandardLayout());
                    break;
                case "gb":
                    KeyboardManager.SetLayout(new GBStandardLayout());
                    break;
                case "dvorak":
                    KeyboardManager.SetLayout(new USDvorakLayout());
                    break;
                case "tr":
                    KeyboardManager.SetLayout(new TRStandardLayout());
                    break;
                default:
                    Console.WriteLine("Bilinmeyen klavye duzeni; Turkce duzen kullaniliyor.");
                    KeyboardManager.SetLayout(new TRStandardLayout());
                    break;
            }
        }

        protected override void Run() { }

        private void HaltSystem()
        {
            Console.WriteLine();
            Console.WriteLine("Sistem durduruldu.");

            while (true) TimerManager.Wait(1000);
        }
    }
}
