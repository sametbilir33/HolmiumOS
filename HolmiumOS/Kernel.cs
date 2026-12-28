/*
 * HolmiumOS - A custom operating system project based on CosmosOS
 *
 * Copyright (C) 2026 Samet Bilir
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License
 * as published by the Free Software Foundation, either version 3
 * of the License, or (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.
 */

using HolmiumOS.Network;
using HolmiumOS.Storage;
using HolmiumOS.System;
using HolmiumOS.Messaging.Logging;
using Sys = Cosmos.Kernel.System;
using System.Diagnostics;

using Cosmos.Kernel.System.Input;
using Cosmos.Kernel.System.Input.Layouts;

namespace HolmiumOS
{
    public class Kernel : Sys.Kernel
    {
        public static long BootTimestamp { get; private set; }

        protected override void BeforeRun()
        {
            BootTimestamp = Stopwatch.GetTimestamp();

            LogManager.Info("Kernel", "HolmiumOS booting...");

            ////////////////////////////
            KeyboardManager.SetLayout(new TRStandardLayout());
            ////////////////////////////


            if (!StorageManager.Initialize())
            {
                LogManager.Error("Kernel", "HolmiumOS baslatilamadi: Storage initialization failed.");
                Current?.Stop();
                return;
            }

            InitializeSystem();
            HostnameManager.Initialize();
            NetworkManager.Init();

            try
            {
                LogManager.Info("Kernel", "Starting GUI...");
                if (StorageManager.IsLiveMode)
                {
                    if (!UserManager.UserExists("root"))
                        UserManager.CreateRoot("root");

                    UserManager.Login("root", "root");
                    UserConfig.ApplyForCurrentUser();
                    GUI.Init.Start(StorageManager.IsLiveMode);
                }
            }
            catch (Exception ex)
            {
                LogManager.Error("Kernel", "GUI baslatilirken hata olustu: " + ex.GetType().Name + ": " + ex.Message);
                Sys.Power.Halt();
            }
        }

        private void InitializeSystem()
        {
            LogManager.Info("Kernel", "Initializing system directories...");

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

            LogManager.Info("Kernel", "System directories initialized.");
        }
        protected override void Run() { }
    }
}