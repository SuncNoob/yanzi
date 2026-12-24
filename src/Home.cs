using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Yanzi
{
    /// <summary>The resident form: the bird waits on the taskbar until it is asked for something.</summary>
    static class Home
    {
        public static int Run(string picture)
        {
            bool first; using (var one = new Mutex(true, @"Local\yanzi", out first)) using (call = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\yanzi.call"))
            {
                if (!first) { call.Set(); return 0; }       // it is there already: it is asked to show itself
                int code = 0; var t = new Thread(delegate() { code = Sit(picture); }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); return code;
            }
        }

        static EventWaitHandle call;

        static int Sit(string picture)
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var brain = Access.Brain(); Setup setup = null;
            using (var perch = new Perch()) using (var ask = new Ask())
            {
                var apps = new Apps(); var ways = new Routes(Path.Combine(Access.Folder, "routes.jsonl")); Pilot now = null; Eye eye = null; Rectangle spot = Rectangle.Empty; IntPtr was = IntPtr.Zero; TaskCompletionSource<string> answer = null; CancellationTokenSource hearing = null;
                perch.Moved = r => { spot = r; var e = eye; if (e != null) e.Hide = r; };
                // The eye is open only while there is work.
                Action<string> start = goal =>
                {
                    var from = was; eye = new Eye(1280) { Hide = spot }; var reader = new Reader(); var body = new Body(eye, reader, apps); body.Welcome(from); var log = new Log(Path.Combine(Access.Folder, "runs"), false); var pilot = new Pilot(eye, reader, body, brain, log) { MostSeconds = 600, Ways = ways }; now = pilot;
                    pilot.Say = words => perch.Set(Mood.Working, words);
                    pilot.AskPerson = q => { var wait = answer = new TaskCompletionSource<string>(); perch.Set(Mood.Trouble, q); perch.BeginInvoke((Action)(() => ask.Open(perch.Spot, q, brain.Ears))); return wait.Task.Wait(300000) ? wait.Task.Result : null; };
                    perch.Set(Mood.Working, goal);
                    Task.Run(() => { try { if (from != IntPtr.Zero) Windows.Raise(from); Thread.Sleep(120); Person.Forget(); var end = pilot.Run(goal); perch.Set(end.Ok ? Mood.Done : Mood.Trouble, end.Text); if (end.Ok) Task.Run(() => pilot.Learn(goal, end.Seconds)); } catch (Exception) { perch.Set(Mood.Trouble, "没有做完：程序自己出了意外"); throw; } finally { now = null; var e = eye; eye = null; e.Dispose(); log.Dispose(); } });
                };
                Action<string> said = text => { var a = answer; if (a != null) { answer = null; a.TrySetResult(text); } else start(text); };
                ask.Said += said;
                ask.VisibleChanged += delegate { if (!ask.Visible && answer != null) ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(200); var a = answer; if (a != null && !ask.Visible) { answer = null; a.TrySetResult(null); } }); if (!ask.Visible && hearing != null) hearing.Cancel(); };
                ask.Talk += delegate
                {
                    if (hearing != null) { hearing.Cancel(); return; }
                    var c = hearing = new CancellationTokenSource(); ask.Hear(true, 0);
                    Task.Run(() =>
                    {
                        string error = null, words = null; byte[] wav = Ear.Listen(20, v => ask.Hear(true, v), c.Token); hearing = null; ask.Hear(false, 0);
                        if (wav != null && brain != null) { perch.Set(Mood.Listening, "在听写"); words = brain.Hear(wav, out error); }
                        ask.BeginInvoke((Action)(() => { if (string.IsNullOrEmpty(words)) { perch.Set(Mood.Trouble, wav == null ? "没有听到声音" : "没听清：" + error); return; } ask.Hide(); said(words); }));
                    });
                };
                Action settings = () =>
                {
                    if (setup != null) { Windows.Raise(setup.Handle); return; } ask.Hide(); setup = new Setup(Access.Load());
                    setup.Ready = (d, b, words) => { try { Access.Save(d); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; perch.Set(Mood.Trouble, "没有存成：" + e.Message); return; } var was1 = brain; brain = b; if (was1 != null) was1.Rest(); perch.Set(b.How(b.Fast).Usual > 0 ? Mood.Done : Mood.Trouble, words); };
                    setup.FormClosed += delegate { setup.Dispose(); setup = null; }; setup.Show(); Windows.Raise(setup.Handle);
                };
                Action open = () => { if (now != null) return; if (brain == null) { settings(); return; } was = Native.GetForegroundWindow(); ask.Open(perch.Spot, null, brain.Ears); brain.Prepare(); };
                perch.Pressed += delegate { if (now != null) { now.Stop(); return; } if (ask.Visible) ask.Hide(); else open(); };
                var menu = new ContextMenuStrip(); menu.Items.Add("设置", null, delegate { settings(); }); menu.Items.Add("运行记录", null, delegate { string runs = Path.Combine(Access.Folder, "runs"); Directory.CreateDirectory(runs); System.Diagnostics.Process.Start(runs); }); menu.Items.Add("退出", null, delegate { if (now != null) now.Stop(); Application.Exit(); });
                perch.Asked += delegate { menu.Items[0].Enabled = now == null; Windows.Raise(perch.Handle); var at = perch.Spot; menu.Show(at.Location, ToolStripDropDownDirection.AboveRight); };
                ThreadPool.RegisterWaitForSingleObject(call, delegate { try { perch.BeginInvoke(open); } catch (InvalidOperationException) { } }, null, -1, false);
                if (picture == null) perch.Shown += delegate { if (brain == null) perch.BeginInvoke(settings); else perch.Set(Mood.Done, "点我，说要做什么"); };
                Person.Watch(); Person.Halt += delegate { var p = now; if (p != null) p.Stop(); };
                if (picture != null)        // yanzi sit <folder>: takes pictures of each state for checking the look, then leaves
                {
                    int n = 0; var shots = new System.Windows.Forms.Timer { Interval = 900 };
                    Action<string> snap = name => { var at = perch.Spot; var b = new Rectangle(at.X - 210, at.Y - 330, 1300, 400); b.Intersect(Screen.PrimaryScreen.Bounds); using (var bmp = new Bitmap(b.Width, b.Height)) { using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(b.Location, Point.Empty, b.Size); bmp.Save(Path.Combine(picture, name + ".png")); } };
                    shots.Tick += delegate
                    {
                        switch (n++)
                        {
                            case 0: snap("idle"); perch.Set(Mood.Working, "点「保存」"); break; case 1: snap("work"); perch.Set(Mood.Trouble, "需要你来：这里要输入密码"); break; case 2: snap("trouble"); perch.Set(Mood.Idle, ""); ask.Open(perch.Spot, null); break;
                            case 3: snap("ask"); ask.Hide(); ask.Open(perch.Spot, "要把这封邮件发给张三吗？"); break; default: snap("question"); ask.Hide(); Application.Exit(); break;
                        }
                    };
                    shots.Start();
                }
                Application.Run(perch); return 0;
            }
        }
    }
}
