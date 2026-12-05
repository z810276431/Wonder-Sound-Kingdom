using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using WonderSound.Core;

namespace WonderSound.Tests
{
    public sealed partial class NavigationTests
    {
        [UnityTest]
        public IEnumerator UpdateConfirmationRequiresAnExplicitChoiceAndEditorCannotInstall()
        {
            yield return Press(Key.Escape);
            var release = new UpdateResult { status = UpdateStatus.Available, version = "v0.4.2", notes = "新版内容。" + new string('新', 220), package = new ReleaseAsset { size = 120000000 } };
            typeof(GameFlowManager).GetField("lastUpdate", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(flow, release);
            FlowCall("ShowUpdates", true); yield return null;
            Assert.That(FlowField<List<MenuEntry>>("choices")[0].speech, Contains.Item("up_review"));
            yield return Press(Key.Enter); Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.UpdateConfirm));
            CaptureRegion("automatic-update-confirm");
            yield return Press(Key.Escape); Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.Updates));
            var service = root.GetComponent<UpdateService>(); Assert.That(service.IsDownloading, Is.False);
            yield return Press(Key.Enter); yield return Press(Key.Enter);
            Assert.That(service.IsDownloading, Is.False, "Editor was allowed to replace the project.");
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.UpdateConfirm));
        }
        [UnityTest]
        public IEnumerator FileTransferStreamsValidatesLengthAndHonorsCancellation()
        {
            var service = root.GetComponent<UpdateService>();
            MethodInfo method = typeof(UpdateService).GetMethod("Transfer", BindingFlags.Instance | BindingFlags.NonPublic);
            byte[] bytes = new byte[1024 * 256]; new System.Random(123).NextBytes(bytes);
            using (var listener = new HttpListener())
            {
                int port; var available = new TcpListener(IPAddress.Loopback, 0); available.Start(); port = ((IPEndPoint)available.LocalEndpoint).Port; available.Stop();
                string url = "http://127.0.0.1:" + port + "/"; listener.Prefixes.Add(url); listener.Start();
                Task response = Task.Run(() => { var context = listener.GetContext(); context.Response.ContentLength64 = bytes.Length; context.Response.OutputStream.Write(bytes, 0, bytes.Length); context.Response.Close(); });
                bool done = false, success = false; string file = Path.Combine(directory, "download.zip");
                yield return service.StartCoroutine((IEnumerator)method.Invoke(service, new object[] { url, file, (long)bytes.Length, CancellationToken.None, new Action<int>(n => { }), new Action<bool>(value => { success = value; done = true; }) }));
                Assert.That(done && success, Is.True); CollectionAssert.AreEqual(bytes, File.ReadAllBytes(file));
                Assert.That(response.Wait(5000), Is.True);
                response = Task.Run(() => { var context = listener.GetContext(); context.Response.ContentLength64 = bytes.Length; context.Response.OutputStream.Write(bytes, 0, bytes.Length); context.Response.Close(); });
                success = true;
                yield return service.StartCoroutine((IEnumerator)method.Invoke(service, new object[] { url, Path.Combine(directory, "truncated.zip"), (long)bytes.Length + 1, CancellationToken.None, new Action<int>(n => { }), new Action<bool>(value => success = value) }));
                Assert.That(success, Is.False, "Wrong download length accepted."); Assert.That(response.Wait(5000), Is.True);
                using (var cancel = new CancellationTokenSource())
                {
                    cancel.Cancel(); success = true;
                    yield return service.StartCoroutine((IEnumerator)method.Invoke(service, new object[] { url, Path.Combine(directory, "cancelled.zip"), (long)bytes.Length, cancel.Token, new Action<int>(n => { }), new Action<bool>(value => success = value) }));
                    Assert.That(success, Is.False, "Cancelled transfer was reported successful.");
                }
                listener.Stop();
            }
        }
        [UnityTest]
        public IEnumerator LeavingUpdatePageCancelsCheckAndRestoresBackgroundSetting()
        {
            yield return Press(Key.Escape); bool original = Application.runInBackground;
            FlowCall("ShowUpdates", true); FlowCall("CheckUpdates");
            Assert.That(Application.runInBackground, Is.True);
            yield return Press(Key.Escape);
            Assert.That(FlowField<KingdomScreen>("screen"), Is.EqualTo(KingdomScreen.Home));
            Assert.That(root.GetComponent<UpdateService>().IsChecking, Is.False);
            Assert.That(Application.runInBackground, Is.EqualTo(original));
        }
    }
}
