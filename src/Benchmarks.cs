using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DerrtyOptimizer
{
    class GpuAdapterInfo
    {
        public string Name;
        public string DriverVersion;
        public int Width;
        public int Height;
        public int RefreshRate;
        public bool IsPci;
    }

    partial class Program
    {
        // --- БЕНЧМАРК 1: СКОРОСТЬ ИНТЕРНЕТА ---
        static void BenchInternet()
        {
            UiCore.BeginScreen("ТЕСТ СКОРОСТИ ИНТЕРНЕТА (DOWNLOAD + ПИНГ)");

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                UiCore.WriteLine("  Этап 1/2: Проверка пинга и стабильности (1.1.1.1)...", UiCore.TEXT_PRIMARY, false);
                List<long> pings = new List<long>();
                int lost = 0;
                using (Ping pinger = new Ping())
                {
                    for (int i = 0; i < 6 && !BenchCancelled; i++)
                    {
                        try
                        {
                            PingReply rep = pinger.Send("1.1.1.1", 1500);
                            if (rep.Status == IPStatus.Success) pings.Add(rep.RoundtripTime);
                            else lost++;
                        }
                        catch { lost++; }
                        if (!BenchCancelled) Thread.Sleep(100);
                    }
                }

                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }

                long pMin = 0, pMax = 0;
                double pAvg = 0;
                if (pings.Count > 0)
                {
                    pMin = pings[0]; pMax = pings[0]; long pSum = 0;
                    for (int i = 0; i < pings.Count; i++)
                    {
                        if (pings[i] < pMin) pMin = pings[i];
                        if (pings[i] > pMax) pMax = pings[i];
                        pSum += pings[i];
                    }
                    pAvg = (double)pSum / pings.Count;
                    UiCore.WriteLine(string.Format("  Пинг:  Avg = {0:F1} мс  |  Min = {1} мс  |  Разброс = {2} мс  |  Потерь = {3}/6", pAvg, pMin, pMax - pMin, lost), UiCore.SEM_OK, false);
                    UiCore.WriteEmptyLine();
                }
                else
                {
                    UiCore.WriteLine("  Пинг:  Нет ответа от 1.1.1.1", UiCore.SEM_ERR, false);
                    UiCore.WriteEmptyLine();
                }

                UiCore.WriteLine("  Этап 2/2: Загрузка (4 потока, 8 сек, 1-я сек разгона не учитывается)...", UiCore.TEXT_PRIMARY, false);

                try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
                if (ServicePointManager.DefaultConnectionLimit < 8)
                {
                    ServicePointManager.DefaultConnectionLimit = 8;
                }

                string[] names = new string[] { "Selectel (RU)", "Cloudflare CDN", "OVH Europe" };
                string[] urls = new string[]
                {
                    "https://speedtest.selectel.ru/100MB",
                    "https://speed.cloudflare.com/__down?bytes=104857600",
                    "https://proof.ovh.net/files/100Mb.dat"
                };

                const int streamCount = 4;
                const long maxTotalBytes = 400L * 1024 * 1024;
                const int warmupMs = 1000;
                const int totalMs = 8000;

                double mbps = 0;
                double mbs = 0;
                string usedServer = "";
                bool ok = false;

                for (int u = 0; u < urls.Length && !ok && !BenchCancelled; u++)
                {
                    UiCore.WriteLine("  Подключение к " + names[u] + "...", UiCore.TEXT_PRIMARY, false);
                    bool drewBar = false;
                    object reqLock = new object();
                    HttpWebRequest[] activeReqs = new HttpWebRequest[streamCount];
                    bool stopFlag = false;
                    long totalBytes = 0;
                    long firstByteTick = 0;
                    long lastByteTick = 0;
                    int activeWorkers = streamCount;

                    HttpWebResponse resp0 = null;
                    Uri resolvedUri = null;
                    try
                    {
                        resp0 = OpenHttpsResponseFollowRedirects(urls[u], 3, delegate(HttpWebRequest r)
                        {
                            lock (reqLock)
                            {
                                activeReqs[0] = r;
                                if (BenchCancelled) { try { r.Abort(); } catch { } }
                            }
                        }, out resolvedUri);
                    }
                    catch (WebException we)
                    {
                        if (we.Response != null) { try { we.Response.Close(); } catch { } }
                    }
                    catch { }

                    if (BenchCancelled)
                    {
                        if (resp0 != null) { try { resp0.Close(); } catch { } }
                        break;
                    }

                    if (resp0 == null || resolvedUri == null)
                    {
                        if (resp0 != null) { try { resp0.Close(); } catch { } }
                        UiCore.WriteLine("    Сервер недоступен, пробую следующий...", UiCore.TEXT_SECONDARY, false);
                        continue;
                    }

                    string workerUrl = resolvedUri.AbsoluteUri;
                    Thread[] workers = new Thread[streamCount];
                    bool[] workerStarted = new bool[streamCount];

                    using (System.Threading.Timer watchdog = new System.Threading.Timer(delegate(object state)
                    {
                        lock (reqLock)
                        {
                            stopFlag = true;
                            for (int k = 0; k < activeReqs.Length; k++)
                            {
                                if (activeReqs[k] != null) { try { activeReqs[k].Abort(); } catch { } }
                            }
                        }
                    }, null, totalMs + 4000, Timeout.Infinite))
                    {
                        for (int w = 0; w < streamCount; w++)
                        {
                            int wid = w;
                            HttpWebResponse initialResp = (w == 0) ? resp0 : null;
                            workers[w] = new Thread(delegate()
                            {
                                HttpWebResponse myResp = initialResp;
                                byte[] wBuf = new byte[65536];
                                try
                                {
                                    if (myResp == null)
                                    {
                                        bool shouldStop;
                                        lock (reqLock) { shouldStop = stopFlag || BenchCancelled; }
                                        if (shouldStop) return;

                                        Uri dummyUri;
                                        myResp = OpenHttpsResponseFollowRedirects(workerUrl, 2, delegate(HttpWebRequest r)
                                        {
                                            lock (reqLock)
                                            {
                                                activeReqs[wid] = r;
                                                if (stopFlag || BenchCancelled) { try { r.Abort(); } catch { } }
                                            }
                                        }, out dummyUri);
                                    }

                                    if (myResp == null) return;
                                    using (myResp)
                                    using (Stream st = myResp.GetResponseStream())
                                    {
                                        while (!BenchCancelled)
                                        {
                                            bool shouldStop;
                                            lock (reqLock) { shouldStop = stopFlag; }
                                            if (shouldStop) break;

                                            int read = st.Read(wBuf, 0, wBuf.Length);
                                            if (read <= 0) break;

                                            long nowTick = Stopwatch.GetTimestamp();
                                            Interlocked.CompareExchange(ref firstByteTick, nowTick, 0);
                                            Interlocked.Exchange(ref lastByteTick, nowTick);
                                            long curTot = Interlocked.Add(ref totalBytes, read);
                                            if (curTot >= maxTotalBytes)
                                            {
                                                lock (reqLock) { stopFlag = true; }
                                                break;
                                            }
                                        }
                                    }
                                }
                                catch (WebException we)
                                {
                                    if (we.Response != null) { try { we.Response.Close(); } catch { } }
                                }
                                catch { }
                                finally
                                {
                                    lock (reqLock) { activeReqs[wid] = null; }
                                    Interlocked.Decrement(ref activeWorkers);
                                }
                            });
                            workers[w].IsBackground = true;
                            try
                            {
                                workers[w].Start();
                                if (w == 0) resp0 = null;
                                workerStarted[w] = true;
                            }
                            catch
                            {
                                if (w == 0 && resp0 != null) { try { resp0.Close(); } catch { } resp0 = null; }
                                Interlocked.Decrement(ref activeWorkers);
                            }
                        }

                        bool warmupDone = false;
                        long warmupBytes = 0;
                        double warmupSec = 0;
                        long endBytes = 0;
                        double endSec = 0;
                        bool capturedEnd = false;
                        Stopwatch waitSw = Stopwatch.StartNew();

                        while (Interlocked.CompareExchange(ref activeWorkers, 0, 0) > 0)
                        {
                            if (BenchCancelled)
                            {
                                lock (reqLock)
                                {
                                    stopFlag = true;
                                    for (int k = 0; k < activeReqs.Length; k++)
                                    {
                                        if (activeReqs[k] != null) { try { activeReqs[k].Abort(); } catch { } }
                                    }
                                }
                                break;
                            }

                            long fTick = Interlocked.Read(ref firstByteTick);
                            if (fTick > 0)
                            {
                                double elapsedSec = (Stopwatch.GetTimestamp() - fTick) / (double)Stopwatch.Frequency;
                                long curBytes = Interlocked.Read(ref totalBytes);

                                if (!warmupDone && elapsedSec >= (warmupMs / 1000.0))
                                {
                                    warmupDone = true;
                                    warmupBytes = curBytes;
                                    warmupSec = elapsedSec;
                                }

                                int pct = (int)Math.Min(100, Math.Max((curBytes * 100L) / maxTotalBytes, (long)((elapsedSec * 100000.0) / totalMs)));
                                if (!warmupDone)
                                {
                                    DrawProgressBar(pct, 100, string.Format("Разгон TCP... ({0:F1} МБ)", curBytes / 1048576.0));
                                }
                                else
                                {
                                    double sSec = Math.Max(0.1, elapsedSec - warmupSec);
                                    double sMbps = ((curBytes - warmupBytes) * 8.0) / (sSec * 1000000.0);
                                    DrawProgressBar(pct, 100, string.Format("{0:F1} Мбит/с ({1:F1} МБ)", sMbps, curBytes / 1048576.0));
                                }
                                drewBar = true;

                                if (elapsedSec >= (totalMs / 1000.0) || curBytes >= maxTotalBytes)
                                {
                                    endBytes = curBytes;
                                    endSec = elapsedSec;
                                    capturedEnd = true;
                                    lock (reqLock)
                                    {
                                        stopFlag = true;
                                        for (int k = 0; k < activeReqs.Length; k++)
                                        {
                                            if (activeReqs[k] != null) { try { activeReqs[k].Abort(); } catch { } }
                                        }
                                    }
                                    break;
                                }
                            }
                            else if (waitSw.ElapsedMilliseconds >= totalMs)
                            {
                                lock (reqLock)
                                {
                                    stopFlag = true;
                                    for (int k = 0; k < activeReqs.Length; k++)
                                    {
                                        if (activeReqs[k] != null) { try { activeReqs[k].Abort(); } catch { } }
                                    }
                                }
                                break;
                            }

                            Thread.Sleep(100);
                        }

                        for (int w = 0; w < streamCount; w++)
                        {
                            if (workerStarted[w])
                            {
                                try { workers[w].Join(3000); } catch { }
                            }
                        }

                        if (BenchCancelled) break;

                        if (!capturedEnd)
                        {
                            endBytes = Interlocked.Read(ref totalBytes);
                            long fTick = Interlocked.Read(ref firstByteTick);
                            long lTick = Interlocked.Read(ref lastByteTick);
                            endSec = (fTick > 0 && lTick > fTick) ? ((lTick - fTick) / (double)Stopwatch.Frequency) : 0;
                        }

                        long steadyBytes = warmupDone ? (endBytes - warmupBytes) : 0;
                        double steadySec = warmupDone ? (endSec - warmupSec) : 0;

                        if (warmupDone && steadySec >= 0.5 && steadyBytes > 262144)
                        {
                            mbs = (steadyBytes / 1048576.0) / steadySec;
                            mbps = (steadyBytes * 8.0) / (steadySec * 1000000.0);
                            usedServer = names[u];
                            ok = true;
                        }
                        else if (endBytes > 262144 && endSec > 0.05)
                        {
                            mbs = (endBytes / 1048576.0) / endSec;
                            mbps = (endBytes * 8.0) / (endSec * 1000000.0);
                            usedServer = names[u];
                            ok = true;
                        }
                    }

                    if (ok)
                    {
                        DrawProgressBar(100, 100, "Замер завершён");
                        UiCore.WriteEmptyLine();
                        break;
                    }
                    else if (!BenchCancelled)
                    {
                        if (drewBar) UiCore.WriteEmptyLine();
                        UiCore.WriteLine("    Сервер недоступен или прерван, пробую следующий...", UiCore.TEXT_SECONDARY, false);
                    }
                }

                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест скорости интернета прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }

                List<AdviceItem> tips = new List<AdviceItem>();
                if (ok)
                {
                    UiCore.DrawResultBox("ИТОГ ТЕСТА СЕТИ", new string[]
                    {
                        UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("СКОРОСТЬ ЗАГРУЗКИ:  {0:F1} Мбит/с  ({1:F1} МБ/с)", mbps, mbs) + UiCore.Normal(),
                        UiCore.Fg(UiCore.TEXT_SECONDARY) + "Сервер: " + usedServer
                    }, UiCore.SEM_OK);

                    if (mbps >= 90)
                        tips.Add(MakeTip("СКОРОСТЬ", ConsoleColor.Green, "Отличный канал — 100+ Мбит/с с запасом хватает для игр, стримов и быстрых скачиваний."));
                    else if (mbps >= 30)
                        tips.Add(MakeTip("СКОРОСТЬ", ConsoleColor.Yellow, "Нормальная скорость для игр и видео. Если тариф выше — проверь, не сидит ли ПК на Wi-Fi 2.4 ГГц или на кабеле 100 Мбит."));
                    else
                        tips.Add(MakeTip("СКОРОСТЬ", ConsoleColor.Red, "Низкая скорость загрузки. Проверь фоновые скачивания/торренты, переключись на кабель или перезагрузи роутер."));
                }
                else
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Не удалось подключиться ни к одному тестовому серверу.", UiCore.SEM_ERR, true);
                    tips.Add(MakeTip("СЕТЬ", ConsoleColor.Red, "Проверь интернет-соединение, VPN или настройки брандмауэра."));
                }

                if (lost > 0)
                    tips.Add(MakeTip("ПИНГ", ConsoleColor.Red, "Есть потеря пакетов — проверь кабель, сигнал Wi-Fi и стабильность роутера."));
                else if (pings.Count > 0 && (pMax - pMin) <= 10)
                    tips.Add(MakeTip("ПИНГ", ConsoleColor.Green, "Пинг стабильный и без потерь — сеть готова к онлайн-играм."));

                DrawAdviceBox("СОВЕТ", tips);
            }
            finally
            {
                BenchRunning = false;
                Pause();
            }
        }

        static HttpWebResponse OpenHttpsResponseFollowRedirects(string startUrl, int maxRedirects, Action<HttpWebRequest> onRequestCreated, out Uri finalUri)
        {
            finalUri = null;
            Uri currentUri = new Uri(startUrl);
            for (int hop = 0; hop <= maxRedirects; hop++)
            {
                if (BenchCancelled) return null;
                if (!currentUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                    return null;

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(currentUri);
                req.Timeout = 5000;
                req.ReadWriteTimeout = 5000;
                req.KeepAlive = true;
                req.AllowAutoRedirect = false;
                req.UserAgent = "Mozilla/5.0";
                req.Proxy = WebRequest.DefaultWebProxy;
                if (onRequestCreated != null) onRequestCreated(req);

                HttpWebResponse resp = (HttpWebResponse)req.GetResponse();
                int code = (int)resp.StatusCode;
                if (code == 200)
                {
                    finalUri = currentUri;
                    return resp;
                }
                if (code == 301 || code == 302 || code == 303 || code == 307 || code == 308)
                {
                    string loc = resp.Headers["Location"];
                    resp.Close();
                    if (string.IsNullOrEmpty(loc)) return null;
                    currentUri = new Uri(currentUri, loc);
                    continue;
                }
                resp.Close();
                return null;
            }
            return null;
        }

        // --- БЕНЧМАРК 2: ПРОЦЕССОР (SINGLE-CORE & MULTI-CORE) ---
        static void BenchCpu()
        {
            UiCore.BeginScreen("ТЕСТ ПРОЦЕССОРА (SINGLE-CORE И MULTI-CORE)");

            int threads = Environment.ProcessorCount;
            if (threads < 1) threads = 1;
            UiCore.WriteLine(string.Format("  Обнаружено логических потоков: {0}", threads), UiCore.TEXT_PRIMARY, false);
            UiCore.WriteEmptyLine();

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                UiCore.WriteLine("  Прогрев JIT и частот процессора (400 мс)...", UiCore.TEXT_SECONDARY, false);
                RunCpuLoad(1, 400);
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест процессора прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }

                UiCore.WriteLine("  [1/2] Тест одного ядра (Single-Core, 2 сек)...", UiCore.TEXT_PRIMARY, false);
                long singleOps = RunCpuLoad(1, 2000);
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест процессора прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                int singleScore = (int)(singleOps / 10);
                UiCore.WriteLine(string.Format("        Single-Core:  {0} баллов", singleScore), UiCore.SEM_OK, true);

                UiCore.WriteEmptyLine();
                UiCore.WriteLine(string.Format("  [2/2] Тест всех потоков (Multi-Core, {0} потоков, 2 сек)...", threads), UiCore.TEXT_PRIMARY, false);
                long multiOps = RunCpuLoad(threads, 2000);
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест процессора прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                int multiScore = (int)(multiOps / 10);
                double ratio = singleScore > 0 ? ((double)multiScore / singleScore) : 0;
                UiCore.WriteLine(string.Format("        Multi-Core:   {0} баллов  (масштабирование x{1:F2})", multiScore, ratio), UiCore.SEM_OK, true);

                UiCore.DrawResultBox("ИТОГ ТЕСТА CPU", new string[]
                {
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("SINGLE-CORE: {0}   |   MULTI-CORE: {1}   |   x{2:F2}", singleScore, multiScore, ratio) + UiCore.Normal()
                }, UiCore.SEM_OK);

                List<AdviceItem> tips = new List<AdviceItem>();
                tips.Add(MakeTip("ОРИЕНТИР", Accent, "Single-Core отвечает за отзывчивость Windows и FPS в играх (CS2, Dota 2, Valorant); Multi-Core — за рендер, архивы и тяжёлые сцены."));
                if (threads >= 4 && ratio < (threads * 0.40))
                {
                    tips.Add(MakeTip("ВНИМАНИЕ", ConsoleColor.Yellow, "Масштабирование по ядрам ниже нормы — возможно, процессор упёрся в перегрев (троттлинг), лимит мощности или фоновые программы."));
                }
                else
                {
                    tips.Add(MakeTip("СТАТУС", ConsoleColor.Green, "Ядра масштабируются ровно — процессор стабильно держит нагрузку без явного сброса частот."));
                }
                tips.Add(MakeTip("СРАВНЕНИЕ", ConsoleColor.Cyan, "Баллы внутренние (DERRTY Bench): удобно прогонять до и после смены режима буста ЦП в пункте [9], чтобы увидеть реальную разницу."));
                DrawAdviceBox("СОВЕТ", tips);
            }
            finally
            {
                BenchRunning = false;
                Pause();
            }
        }

        static long RunCpuLoad(int threadCount, int durationMs)
        {
            long[] counts = new long[threadCount * 8];
            double[] sinks = new double[threadCount * 8];
            Thread[] workers = new Thread[threadCount];
            bool[] workerStarted = new bool[threadCount];

            using (CountdownEvent ready = new CountdownEvent(threadCount))
            using (ManualResetEvent startEvent = new ManualResetEvent(false))
            {
                for (int t = 0; t < threadCount; t++)
                {
                    int slot = t * 8;
                    workers[t] = new Thread(delegate()
                    {
                        ready.Signal();
                        startEvent.WaitOne();
                        try
                        {
                            Stopwatch sw = Stopwatch.StartNew();
                            ulong x = (ulong)(0x9E3779B97F4A7C15UL ^ (ulong)(slot + 1));
                            double acc = 1.0001;
                            long chunks = 0;

                            while (sw.ElapsedMilliseconds < durationMs && !BenchCancelled)
                            {
                                for (int i = 0; i < 2500; i++)
                                {
                                    x ^= x << 13;
                                    x ^= x >> 7;
                                    x ^= x << 17;
                                    acc += Math.Sqrt((double)(x & 0xFFFF) + 1.0);
                                    if (acc > 1e9) acc *= 0.0001;
                                }
                                chunks++;
                            }
                            counts[slot] = chunks;
                            sinks[slot] = acc;
                        }
                        catch { }
                    });
                    workers[t].IsBackground = true;
                    try { workers[t].Priority = ThreadPriority.AboveNormal; } catch { }
                    try
                    {
                        workers[t].Start();
                        workerStarted[t] = true;
                    }
                    catch
                    {
                        ready.Signal();
                    }
                }

                ready.Wait();
                startEvent.Set();
                for (int t = 0; t < threadCount; t++)
                {
                    if (workerStarted[t])
                    {
                        try { workers[t].Join(); } catch { }
                    }
                }
            }

            long total = 0;
            for (int t = 0; t < threadCount; t++) total += counts[t * 8];
            if (sinks[0] < -1.0) Console.Write("");
            return total;
        }

        // --- БЕНЧМАРК 3: ОПЕРАТИВНАЯ ПАМЯТЬ (ОЗУ) ---
        static void BenchRam()
        {
            UiCore.BeginScreen("ТЕСТ ОПЕРАТИВНОЙ ПАМЯТИ (СКОРОСТЬ И ЗАДЕРЖКА)");

            double freeRamMb = GetFreeRamMb();
            if (freeRamMb > 0 && freeRamMb < 768.0)
            {
                UiCore.WriteLine(string.Format("  Недостаточно свободной ОЗУ ({0:F0} МБ, нужно минимум 768 МБ).", freeRamMb), UiCore.SEM_ERR, true);
                Pause();
                return;
            }

            UiCore.WriteLine("  Выделяю буфер 128 МБ (больше кэша L3) для замера реальной скорости ОЗУ...", UiCore.TEXT_SECONDARY, false);
            UiCore.WriteEmptyLine();

            int elemCount = 16777216;
            int threads = Math.Min(Environment.ProcessorCount, 8);
            if (threads < 1) threads = 1;

            long[] src = null;
            long[] dst = null;
            int[] chain = null;
            int[] order = null;

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                src = new long[elemCount];
                dst = new long[elemCount];

                for (int i = 0; i < elemCount; i += 512)
                {
                    src[i] = i;
                    dst[i] = i;
                }

                int passes = 4;
                long[] localSrc = src;
                long[] localDst = dst;

                double secWrite;
                Exception err = RunTimedParallel(threads, elemCount, delegate(int tid, int start, int end)
                {
                    RamWriteKernel(localSrc, start, end, passes);
                }, out secWrite);
                if (err != null) throw err;
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест ОЗУ прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                double writeGbs = ((double)elemCount * 8.0 * passes) / (1073741824.0 * secWrite);
                UiCore.WriteLine(string.Format("  [1/4] Запись (Write):        {0,6:F2} ГБ/с", writeGbs), UiCore.TEXT_PRIMARY, false);

                long[] sums = new long[threads * 8];
                double secRead;
                err = RunTimedParallel(threads, elemCount, delegate(int tid, int start, int end)
                {
                    sums[tid * 8] = RamReadKernel(localSrc, start, end, passes);
                }, out secRead);
                if (err != null) throw err;
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест ОЗУ прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                if (sums[0] == long.MinValue) Console.Write("");
                double readGbs = ((double)elemCount * 8.0 * passes) / (1073741824.0 * secRead);
                UiCore.WriteLine(string.Format("  [2/4] Чтение (Read):         {0,6:F2} ГБ/с", readGbs), UiCore.TEXT_PRIMARY, false);

                int totalBytes = elemCount * 8;
                double secCopy;
                err = RunTimedParallel(threads, totalBytes, delegate(int tid, int startB, int endB)
                {
                    RamCopyKernel(localSrc, localDst, startB, endB, passes);
                }, out secCopy);
                if (err != null) throw err;
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест ОЗУ прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                // Методика STREAM: Copy = чтение из src + запись в dst (2x трафика шины)
                double copyGbs = (2.0 * totalBytes * passes) / (1073741824.0 * secCopy);
                UiCore.WriteLine(string.Format("  [3/4] Копирование (STREAM):  {0,6:F2} ГБ/с", copyGbs), UiCore.TEXT_PRIMARY, false);

                localSrc = null;
                localDst = null;
                src = null;
                dst = null;
                CompactLoh();

                UiCore.Write("  [4/4] Задержка (Latency):    измеряю...", UiCore.TEXT_SECONDARY, false);
                int cacheLines = 1048576;
                chain = new int[cacheLines * 16];
                order = new int[cacheLines];
                for (int i = 0; i < cacheLines; i++) order[i] = i;

                Random rnd = new Random(1337);
                for (int i = cacheLines - 1; i > 0; i--)
                {
                    int j = rnd.Next(i + 1);
                    int tmp = order[i];
                    order[i] = order[j];
                    order[j] = tmp;
                }
                for (int i = 0; i < cacheLines; i++)
                {
                    chain[order[i] * 16] = order[(i + 1) % cacheLines] * 16;
                }
                order = null;

                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест ОЗУ прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }

                int idx = 0;
                for (int i = 0; i < 50000; i++) idx = chain[idx];

                const int hopBlocks = 80;
                const int hopsPerBlock = 62500;
                int totalHops = hopBlocks * hopsPerBlock;
                Stopwatch sw = Stopwatch.StartNew();
                for (int b = 0; b < hopBlocks; b++)
                {
                    if (BenchCancelled) break;
                    for (int i = 0; i < hopsPerBlock; i++)
                    {
                        idx = chain[idx];
                    }
                }
                sw.Stop();
                if (BenchCancelled)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Тест ОЗУ прерван пользователем.", UiCore.SEM_WARN, false);
                    return;
                }
                if (idx == -1) Console.Write("");
                double latencyNs = (Math.Max(0.001, sw.Elapsed.TotalMilliseconds) * 1000000.0) / totalHops;
                UiCore.WriteLine(string.Format("\r  [4/4] Задержка (Latency):    {0,6:F1} нс          ", latencyNs), UiCore.TEXT_PRIMARY, false);

                UiCore.DrawResultBox("ИТОГ ТЕСТА ОЗУ", new string[]
                {
                    UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + string.Format("READ: {0:F1} ГБ/с  |  WRITE: {1:F1} ГБ/с  |  COPY: {2:F1} ГБ/с", readGbs, writeGbs, copyGbs) + UiCore.Normal(),
                    UiCore.Fg(UiCore.SEM_INFO) + string.Format("Оценка задержки доступа (.NET):  ~{0:F1} нс", latencyNs)
                }, UiCore.SEM_OK);

                int dimmCount, dimmMhz;
                bool allEqualSize;
                GetRamModuleInfo(out dimmCount, out dimmMhz, out allEqualSize);
                string speedNote = (dimmMhz > 0) ? (dimmMhz + " МГц") : "частота Н/Д";

                List<AdviceItem> tips = new List<AdviceItem>();
                if (dimmCount == 1)
                {
                    tips.Add(MakeTip("КАНАЛЫ ОЗУ", ConsoleColor.Yellow, "Обнаружена 1 планка ОЗУ (" + speedNote + ") — память работает в одноканальном режиме. Вторая планка заметно повысит пропускную способность и 1% Low FPS."));
                }
                else if (dimmCount >= 2)
                {
                    if (readGbs < 18.0)
                    {
                        tips.Add(MakeTip("КАНАЛЫ ОЗУ", ConsoleColor.Yellow, "Установлено планок: " + dimmCount + " (" + speedNote + "), но скорость чтения ниже 18 ГБ/с — проверь парные слоты (A2/B2) и профиль XMP/EXPO в BIOS."));
                    }
                    else if (!allEqualSize)
                    {
                        tips.Add(MakeTip("КАНАЛЫ ОЗУ", ConsoleColor.Cyan, "Установлено планок: " + dimmCount + " разного объёма (" + speedNote + ") — работает режим Flex, скорость чтения в норме."));
                    }
                    else
                    {
                        tips.Add(MakeTip("КАНАЛЫ ОЗУ", ConsoleColor.Green, "Установлено планок: " + dimmCount + " (" + speedNote + ") — многоканальный режим работает отлично."));
                    }
                }
                else
                {
                    tips.Add(MakeTip("КАНАЛЫ ОЗУ", ConsoleColor.Cyan, string.Format("Список планок через WMI недоступен (часто бывает на распаянной ОЗУ). Текущая скорость чтения: {0:F1} ГБ/с.", readGbs)));
                }
                tips.Add(MakeTip("ТОЧНОСТЬ", Accent, "Значение в .NET выше AIDA64 (из-за TLB и проверок .NET) и подходит для сравнения «до/после». Точные тайминги смотри в AIDA64 / ZenTimings."));
                DrawAdviceBox("СОВЕТ", tips);
            }
            catch (OutOfMemoryException)
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Недостаточно свободной ОЗУ для выделения буфера. Закрой браузер и повтори.", UiCore.SEM_ERR, true);
            }
            catch (Exception ex)
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Ошибка теста ОЗУ: " + ex.Message, UiCore.SEM_ERR, true);
            }
            finally
            {
                BenchRunning = false;
                src = null;
                dst = null;
                chain = null;
                order = null;
                CompactLoh();
                Pause();
            }
        }

        static void RamWriteKernel(long[] buf, int start, int end, int passes)
        {
            if (buf == null || start < 0 || end > buf.Length) return;
            for (int p = 0; p < passes; p++)
            {
                if (BenchCancelled) return;
                long val = 0x123456789ABCDEF0L + p;
                for (int i = start; i < end; i += 4)
                {
                    buf[i] = val;
                    buf[i + 1] = val;
                    buf[i + 2] = val;
                    buf[i + 3] = val;
                }
            }
        }

        static long RamReadKernel(long[] buf, int start, int end, int passes)
        {
            if (buf == null || start < 0 || end > buf.Length) return 0;
            long s0 = 0, s1 = 0, s2 = 0, s3 = 0;
            for (int p = 0; p < passes; p++)
            {
                if (BenchCancelled) return s0 + s1 + s2 + s3;
                for (int i = start; i < end; i += 4)
                {
                    s0 += buf[i];
                    s1 += buf[i + 1];
                    s2 += buf[i + 2];
                    s3 += buf[i + 3];
                }
            }
            return s0 + s1 + s2 + s3;
        }

        static void RamCopyKernel(long[] srcBuf, long[] dstBuf, int startByte, int endByte, int passes)
        {
            int lenB = endByte - startByte;
            for (int p = 0; p < passes; p++)
            {
                if (BenchCancelled) return;
                Buffer.BlockCopy(srcBuf, startByte, dstBuf, startByte, lenB);
            }
        }

        static void GetRamModuleInfo(out int dimmCount, out int speedMhz, out bool allEqualSize)
        {
            dimmCount = 0;
            speedMhz = 0;
            allEqualSize = true;
            long firstCap = -1;
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Capacity, ConfiguredClockSpeed, Speed FROM Win32_PhysicalMemory"))
                using (ManagementObjectCollection col = s.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            long cap = ReadWmiPositiveBytes(mo["Capacity"]);
                            if (cap <= 0L) continue;
                            dimmCount++;
                            if (firstCap < 0) firstCap = cap;
                            else if (cap != firstCap) allEqualSize = false;

                            int clk = ReadWmiPositiveInt(mo["ConfiguredClockSpeed"], 32767);
                            if (clk <= 0) clk = ReadWmiPositiveInt(mo["Speed"], 32767);
                            if (clk > speedMhz) speedMhz = clk;
                        }
                    }
                }
            }
            catch { }
        }

        static double GetFreeRamMb()
        {
            try
            {
                MEMORYSTATUSEX ms = new MEMORYSTATUSEX();
                ms.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref ms))
                {
                    return ms.ullAvailPhys / 1048576.0;
                }
            }
            catch { }
            return -1;
        }

        static void CompactLoh()
        {
            try
            {
                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            catch { }
        }

        static Exception RunTimedParallel(int threads, int totalCount, Action<int, int, int> body, out double elapsedSec)
        {
            elapsedSec = 0.001;
            int chunk = (totalCount / threads) & ~3;
            Thread[] workers = new Thread[threads];
            bool[] workerStarted = new bool[threads];
            Exception workerErr = null;

            using (CountdownEvent ready = new CountdownEvent(threads))
            using (ManualResetEvent startEvent = new ManualResetEvent(false))
            using (CountdownEvent done = new CountdownEvent(threads))
            {
                for (int t = 0; t < threads; t++)
                {
                    int tid = t;
                    int s = t * chunk;
                    int e = (t == threads - 1) ? totalCount : (s + chunk);
                    workers[t] = new Thread(delegate()
                    {
                        ready.Signal();
                        startEvent.WaitOne();
                        try { body(tid, s, e); }
                        catch (Exception ex) { Interlocked.CompareExchange(ref workerErr, ex, null); }
                        finally { done.Signal(); }
                    });
                    workers[t].IsBackground = true;
                    try
                    {
                        workers[t].Start();
                        workerStarted[t] = true;
                    }
                    catch (Exception ex)
                    {
                        Interlocked.CompareExchange(ref workerErr, ex, null);
                        ready.Signal();
                        done.Signal();
                    }
                }

                ready.Wait();
                Stopwatch sw = Stopwatch.StartNew();
                startEvent.Set();
                done.Wait();
                sw.Stop();
                elapsedSec = Math.Max(0.0001, sw.Elapsed.TotalSeconds);

                for (int t = 0; t < threads; t++)
                {
                    if (workerStarted[t])
                    {
                        try { workers[t].Join(); } catch { }
                    }
                }
            }
            return workerErr;
        }

        // --- БЕНЧМАРК 4: ДИСК / SSD ---
        static void BenchDisk()
        {
            UiCore.BeginScreen("ТЕСТ СКОРОСТИ СИСТЕМНОГО ДИСКА (256 МБ)");

            string tempDir = GetSafeUserTempDir();
            if (string.IsNullOrEmpty(tempDir))
            {
                UiCore.WriteLine("  Не удалось безопасно определить пользовательскую папку Temp.", UiCore.SEM_ERR, true);
                Pause();
                return;
            }

            try
            {
                string driveRoot = Path.GetPathRoot(tempDir);
                if (!string.IsNullOrEmpty(driveRoot))
                {
                    DriveInfo di = new DriveInfo(driveRoot);
                    if (di.IsReady && di.AvailableFreeSpace < 1024L * 1024L * 1024L)
                    {
                        UiCore.WriteLine("  На диске меньше 1 ГБ свободного места — тест отменён для безопасности системы.", UiCore.SEM_ERR, true);
                        Pause();
                        return;
                    }
                }
            }
            catch { }

            string tempFile = Path.Combine(tempDir, "derrty_bench_" + Path.GetRandomFileName() + ".tmp");
            const int totalMb = 256;
            const int blockSize = 1024 * 1024; // 1 МБ (кратно 4 КБ / 64 КБ для FILE_FLAG_NO_BUFFERING)
            byte[] block = new byte[blockSize];
            new Random(42).NextBytes(block);

            UiCore.WriteLine("  Временный файл: " + Path.GetFileName(tempFile), UiCore.TEXT_SECONDARY, false);
            UiCore.WriteLine("  Запись: WriteThrough | Чтение: прямой обход кэша ОС (NoBuffering).", UiCore.TEXT_SECONDARY, false);
            UiCore.WriteEmptyLine();

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                using (FileStream fs = new FileStream(
                    tempFile,
                    FileMode.CreateNew,
                    FileAccess.ReadWrite,
                    FileShare.ReadWrite | FileShare.Delete,
                    blockSize,
                    FileOptions.WriteThrough | FileOptions.DeleteOnClose))
                {
                    Stopwatch sw = new Stopwatch();
                    long writtenBytes = 0;

                    for (int i = 1; i <= totalMb; i++)
                    {
                        if (BenchCancelled) break;
                        sw.Start();
                        fs.Write(block, 0, blockSize);
                        sw.Stop();
                        writtenBytes += blockSize;

                        if (i % 16 == 0 || i == totalMb)
                        {
                            DrawProgressBar(i, totalMb, "Запись (WriteThrough)...");
                        }
                    }

                    if (BenchCancelled)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  Тест прерван пользователем, временный файл удалён.", UiCore.SEM_WARN, false);
                        return;
                    }

                    sw.Start();
                    fs.Flush(true);
                    sw.Stop();
                    double writeMbs = (writtenBytes / 1048576.0) / Math.Max(0.01, sw.Elapsed.TotalSeconds);
                    UiCore.WriteEmptyLine();

                    sw.Reset();
                    long totalReadBytes = 0;
                    int lastReportedMb = 0;
                    bool usedNoBuffering = false;

                    IntPtr alignedBuf = IntPtr.Zero;
                    try
                    {
                        alignedBuf = VirtualAlloc(IntPtr.Zero, (UIntPtr)blockSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                        if (alignedBuf != IntPtr.Zero)
                        {
                            using (SafeFileHandle hRead = CreateFile(
                                tempFile,
                                GENERIC_READ,
                                FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
                                IntPtr.Zero,
                                OPEN_EXISTING,
                                FILE_FLAG_NO_BUFFERING | FILE_FLAG_SEQUENTIAL_SCAN,
                                IntPtr.Zero))
                            {
                                if (!hRead.IsInvalid)
                                {
                                    usedNoBuffering = true;
                                    while (!BenchCancelled && totalReadBytes < writtenBytes)
                                    {
                                        uint bytesRead = 0;
                                        sw.Start();
                                        bool okRead = ReadFile(hRead, alignedBuf, (uint)blockSize, out bytesRead, IntPtr.Zero);
                                        sw.Stop();
                                        if (!okRead)
                                        {
                                            usedNoBuffering = false;
                                            break;
                                        }
                                        if (bytesRead == 0) break;

                                        totalReadBytes += bytesRead;
                                        int readMb = (int)(totalReadBytes / blockSize);
                                        if (readMb >= lastReportedMb + 16 || totalReadBytes >= writtenBytes)
                                        {
                                            lastReportedMb = readMb;
                                            DrawProgressBar(Math.Min(readMb, totalMb), totalMb, "Чтение (NoBuffering)...");
                                        }
                                    }
                                }
                            }
                        }
                    }
                    finally
                    {
                        if (alignedBuf != IntPtr.Zero)
                        {
                            VirtualFree(alignedBuf, UIntPtr.Zero, MEM_RELEASE);
                        }
                    }

                    if (!BenchCancelled && !usedNoBuffering)
                    {
                        fs.Seek(0, SeekOrigin.Begin);
                        sw.Reset();
                        totalReadBytes = 0;
                        lastReportedMb = 0;

                        while (!BenchCancelled)
                        {
                            sw.Start();
                            int r = fs.Read(block, 0, blockSize);
                            sw.Stop();
                            if (r <= 0) break;

                            totalReadBytes += r;
                            int readMb = (int)(totalReadBytes / blockSize);
                            if (readMb >= lastReportedMb + 16 || totalReadBytes >= writtenBytes)
                            {
                                lastReportedMb = readMb;
                                DrawProgressBar(Math.Min(readMb, totalMb), totalMb, "Чтение (Sequential)...");
                            }
                        }
                    }

                    if (BenchCancelled)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  Тест прерван пользователем, временный файл удалён.", UiCore.SEM_WARN, false);
                        return;
                    }

                    double readMbs = (totalReadBytes / 1048576.0) / Math.Max(0.01, sw.Elapsed.TotalSeconds);
                    UiCore.WriteEmptyLine();

                    string diskSummary = usedNoBuffering
                        ? string.Format("ЗАПИСЬ (WriteThrough): {0:F0} МБ/с  |  ЧТЕНИЕ (NoBuffering): {1:F0} МБ/с", writeMbs, readMbs)
                        : string.Format("ЗАПИСЬ (WriteThrough): {0:F0} МБ/с  |  ЧТЕНИЕ (с кэшем ОС): {1:F0} МБ/с", writeMbs, readMbs);
                    UiCore.DrawResultBox("ИТОГ ТЕСТА ДИСКА", new string[]
                    {
                        UiCore.Bold() + UiCore.Fg(UiCore.TEXT_PRIMARY) + diskSummary + UiCore.Normal()
                    }, UiCore.SEM_OK);

                    List<AdviceItem> tips = new List<AdviceItem>();
                    if (writeMbs >= 1000)
                        tips.Add(MakeTip("ЗАПИСЬ", ConsoleColor.Green, "Скорость уровня NVMe SSD — система и игры загружаются максимально быстро."));
                    else if (writeMbs >= 250)
                        tips.Add(MakeTip("ЗАПИСЬ", ConsoleColor.Green, "Хорошая скорость уровня SATA SSD — для Windows и современных игр этого полностью хватает."));
                    else if (writeMbs >= 100)
                        tips.Add(MakeTip("ЗАПИСЬ", ConsoleColor.Yellow, "Скорость уровня HDD или заполненного бюджетного SSD. Проверь свободное место в пункте [2]."));
                    else
                        tips.Add(MakeTip("ЗАПИСЬ", ConsoleColor.Red, "Очень низкая скорость записи (<100 МБ/с). Проверь состояние SMART и свободное место на системном диске."));

                    if (usedNoBuffering)
                        tips.Add(MakeTip("ЧТЕНИЕ", ConsoleColor.Cyan, "Чтение выполнено напрямую с накопителя в обход файлового кэша Windows (FILE_FLAG_NO_BUFFERING). Для теста 4K и очередей используй CrystalDiskMark."));
                    else
                        tips.Add(MakeTip("ЧТЕНИЕ", ConsoleColor.Cyan, "Чтение выполнено через кэш ОС Windows (NoBuffering недоступен на этом диске). Для эталонного замера используй CrystalDiskMark."));
                    DrawAdviceBox("СОВЕТ", tips);
                }
            }
            catch (Exception ex)
            {
                UiCore.WriteEmptyLine();
                UiCore.WriteLine("  Ошибка теста диска: " + ex.Message, UiCore.SEM_ERR, true);
            }
            finally
            {
                BenchRunning = false;
                try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
                Pause();
            }
        }

        // --- БЕНЧМАРК 5: ВИДЕОКАРТА (ТЕЛЕМЕТРИЯ GPU) ---
        static bool IsNvMissing(string val)
        {
            if (string.IsNullOrEmpty(val)) return true;
            string s = val.Trim();
            if (s.Length == 0 || s.StartsWith("[")) return true;
            if (s.IndexOf("N/A", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (s.IndexOf("Not Supported", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        static void BenchGpuMonitor()
        {
            UiCore.BeginScreen("ВИДЕОКАРТА: ХАРАКТЕРИСТИКИ И ЖИВЫЕ ДАТЧИКИ GPU");

            List<GpuAdapterInfo> adapters = new List<GpuAdapterInfo>();
            bool hasPciAdapter = false;
            try
            {
                using (ManagementObjectSearcher gpuS = new ManagementObjectSearcher("SELECT Name, DriverVersion, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate, PNPDeviceID FROM Win32_VideoController"))
                using (ManagementObjectCollection col = gpuS.Get())
                {
                    foreach (ManagementObject mo in col)
                    {
                        using (mo)
                        {
                            string pnpId = mo["PNPDeviceID"] as string ?? "";
                            bool isPci = pnpId.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase);
                            if (isPci) hasPciAdapter = true;

                            GpuAdapterInfo info = new GpuAdapterInfo();
                            info.Name = (mo["Name"] ?? "?").ToString().Trim();
                            info.DriverVersion = (mo["DriverVersion"] ?? "?").ToString().Trim();
                            info.Width = ReadWmiPositiveInt(mo["CurrentHorizontalResolution"], 100000);
                            info.Height = ReadWmiPositiveInt(mo["CurrentVerticalResolution"], 100000);
                            info.RefreshRate = ReadWmiPositiveInt(mo["CurrentRefreshRate"], 2000);
                            info.IsPci = isPci;
                            adapters.Add(info);
                        }
                    }
                }
            }
            catch { }

            for (int a = 0; a < adapters.Count; a++)
            {
                GpuAdapterInfo g = adapters[a];
                if (hasPciAdapter && !g.IsPci) continue;
                string screenTxt = (g.Width > 0 && g.Height > 0 && g.RefreshRate > 0)
                    ? string.Format("{0}x{1} @ {2} Гц", g.Width, g.Height, g.RefreshRate)
                    : "Экран не подключён";
                UiCore.WriteLine(UiCore.TruncatePlain("  Адаптер:      " + g.Name, 80), UiCore.TEXT_PRIMARY, true);
                UiCore.WriteLine(UiCore.TruncatePlain(string.Format("  Драйвер:      {0}  |  Экран: {1}", g.DriverVersion, screenTxt), 80), UiCore.TEXT_SECONDARY, false);
            }

            string nvSmi = FindNvidiaSmi();
            List<AdviceItem> tips = new List<AdviceItem>();

            BenchCancelled = false;
            BenchRunning = true;
            try
            {
                if (nvSmi != null)
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Живые датчики NVIDIA (5 замеров с шагом 1 сек):", UiCore.SEM_OK, true);
                    UiCore.WriteLine("  #   | Темп. | Нагр. |    VRAM (МБ)    | Ядро МГц | Память МГц | Ватт | Кулер", UiCore.TEXT_SECONDARY, false);
                    UiCore.WriteLine("  ----+-------+-------+-----------------+----------+------------+------+------", UiCore.BORDER_MUTED, false);

                    int maxTemp = 0;
                    for (int i = 1; i <= 5 && !BenchCancelled; i++)
                    {
                        int nvCode;
                        string raw = RunCmdEx(nvSmi, "--query-gpu=index,temperature.gpu,utilization.gpu,memory.used,memory.total,clocks.gr,clocks.mem,power.draw,fan.speed --format=csv,noheader,nounits", 5000, out nvCode).Trim();
                        string[] lines = raw.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        bool multiGpu = (lines.Length > 1);

                        for (int g = 0; g < lines.Length; g++)
                        {
                            string[] p = lines[g].Split(',');
                            if (p.Length < 9) continue;

                            string idxLabel = multiGpu ? string.Format("{0}.{1}", i, p[0].Trim()) : i.ToString(CultureInfo.InvariantCulture);

                            int tVal = 0;
                            bool hasTemp = !IsNvMissing(p[1]) &&
                                           int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out tVal) &&
                                           tVal >= 0;
                            if (hasTemp && tVal > maxTemp) maxTemp = tVal;

                            string tempStr = hasTemp ? string.Format("{0,3} C", tVal) : "  Н/Д";
                            string utilStr = IsNvMissing(p[2]) ? "  Н/Д" : string.Format("{0,3}% ", p[2].Trim());
                            string vUsed = IsNvMissing(p[3]) ? "Н/Д" : p[3].Trim();
                            string vTot = IsNvMissing(p[4]) ? "Н/Д" : p[4].Trim();
                            string coreStr = IsNvMissing(p[5]) ? "Н/Д" : p[5].Trim();
                            string memStr = IsNvMissing(p[6]) ? "Н/Д" : p[6].Trim();

                            string pwrStr = " Н/Д";
                            if (!IsNvMissing(p[7]))
                            {
                                double wVal;
                                if (double.TryParse(p[7].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out wVal))
                                    pwrStr = string.Format("{0,4:F0}", wVal);
                                else
                                    pwrStr = PadFixed(p[7].Trim(), 4);
                            }

                            string fanStr = IsNvMissing(p[8]) ? " Н/Д" : string.Format("{0,3}%", p[8].Trim());

                            Rgb rowCol = (hasTemp && tVal >= 80 ? UiCore.SEM_ERR : (hasTemp && tVal >= 65 ? UiCore.SEM_WARN : UiCore.TEXT_PRIMARY));
                            UiCore.WriteLine(string.Format("  {0,-3} | {1,5} | {2,5} | {3,6} / {4,-6} | {5,8} | {6,10} | {7,4} | {8,4}",
                                idxLabel, tempStr, utilStr, vUsed, vTot, coreStr, memStr, pwrStr, fanStr), rowCol, false);
                        }

                        if (i < 5)
                        {
                            for (int s = 0; s < 10 && !BenchCancelled; s++) Thread.Sleep(100);
                        }
                    }

                    if (BenchCancelled)
                    {
                        UiCore.WriteEmptyLine();
                        UiCore.WriteLine("  Мониторинг GPU прерван пользователем.", UiCore.SEM_WARN, false);
                        return;
                    }

                    if (maxTemp > 0 && maxTemp <= 55)
                        tips.Add(MakeTip("ТЕМПЕРАТУРА", ConsoleColor.Green, "В простое температура отличная (" + maxTemp + " C). Под игровой нагрузкой нормой считается до 75-80 C."));
                    else if (maxTemp > 55 && maxTemp < 80)
                        tips.Add(MakeTip("ТЕМПЕРАТУРА", ConsoleColor.Yellow, "Текущая температура " + maxTemp + " C — нормально под нагрузкой или в режиме Fan Stop (вентиляторы стоят до 55-60 C)."));
                    else if (maxTemp >= 80)
                        tips.Add(MakeTip("ПЕРЕГРЕВ", ConsoleColor.Red, "Высокая температура GPU (" + maxTemp + " C)! Проверь продув корпуса, кривую кулеров и состояние термопасты."));
                }
                else
                {
                    UiCore.WriteEmptyLine();
                    UiCore.WriteLine("  Утилита nvidia-smi не найдена (карта AMD / Intel или драйвер без NVSMI).", UiCore.SEM_WARN, false);
                    tips.Add(MakeTip("ДАТЧИКИ", ConsoleColor.Yellow, "Для просмотра температур и частот AMD/Intel используй HWiNFO64 или MSI Afterburner."));
                }

                tips.Add(MakeTip("3D-НАГРУЗКА", Accent, "Консольная утилита без DirectX не нагружает 3D-шейдеры видеокарты. Для честного стресс-теста GPU запускай Unigine Superposition или FurMark."));
                DrawAdviceBox("СОВЕТ", tips);
            }
            finally
            {
                BenchRunning = false;
                Pause();
            }
        }

        static string FindNvidiaSmi()
        {
            string[] paths = new string[]
            {
                Path.Combine(SystemDir, "nvidia-smi.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"NVIDIA Corporation\NVSMI\nvidia-smi.exe")
            };
            for (int i = 0; i < paths.Length; i++)
            {
                if (File.Exists(paths[i])) return paths[i];
            }
            return null;
        }
    }
}
