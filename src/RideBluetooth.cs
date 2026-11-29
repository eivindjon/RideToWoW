using System;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;

namespace RideToWoW
{
    internal sealed class RideBluetooth
    {
        private static readonly MethodInfo AsTask = typeof(System.WindowsRuntimeSystemExtensions).GetMethods().Single(
            method => method.Name == "AsTask" && method.GetGenericArguments().Length == 1 &&
                method.GetParameters().Length == 2 && method.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1" &&
                method.GetParameters()[1].ParameterType == typeof(CancellationToken));

        internal event Action<string> Status;
        internal event Action<RideState> Input;
        internal event Action<bool> Link;

        internal async Task Run(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var adapter = await Request<BluetoothAdapter>(BluetoothAdapter.GetDefaultAsync(), token, 6000);
                    if (adapter == null || !adapter.IsLowEnergySupported)
                        throw new InvalidOperationException("Windows could not find a Bluetooth LE adapter.");
                    Status("Looking for Zwift Ride · wake both controllers");
                    var address = await Scan(token);
                    Status("Found the left controller · connecting …");
                    await Connect(address, token);
                    Status("Disconnected · reconnecting …");
                }
                catch (OperationCanceledException) { break; }
                catch (Exception error)
                {
                    if (token.IsCancellationRequested) break;
                    Status(error.GetBaseException().Message + " Retrying …");
                }
                if (!token.IsCancellationRequested)
                    try { await Task.Delay(1500, token); } catch (OperationCanceledException) { break; }
            }
        }

        private sealed class Address
        {
            internal ulong Value;
            internal BluetoothAddressType Type;
        }

        private static async Task<Address> Scan(CancellationToken token)
        {
            var found = new TaskCompletionSource<Address>(TaskCreationOptions.RunContinuationsAsynchronously);
            var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
            watcher.Received += (sender, args) =>
            {
                foreach (var data in args.Advertisement.ManufacturerData)
                {
                    if (data.CompanyId != 0x094A || data.Data.Length < 1) continue;
                    using (var reader = DataReader.FromBuffer(data.Data))
                    {
                        if (reader.ReadByte() == 8 && args.IsConnectable)
                            found.TrySetResult(new Address { Value = args.BluetoothAddress, Type = args.BluetoothAddressType });
                    }
                }
            };
            watcher.Stopped += (sender, args) =>
            {
                if (args.Error != BluetoothError.Success)
                    found.TrySetException(new InvalidOperationException("Bluetooth: " + args.Error + ". Make sure Bluetooth is on."));
            };
            try
            {
                watcher.Start();
                using (token.Register(() => found.TrySetCanceled()))
                    return await found.Task.ConfigureAwait(false);
            }
            finally { watcher.Stop(); }
        }

        private async Task Connect(Address address, CancellationToken token)
        {
            var device = await Request<BluetoothLEDevice>(
                BluetoothLEDevice.FromBluetoothAddressAsync(address.Value, address.Type), token, 8000);
            if (device == null) throw new InvalidOperationException("Could not open the controller.");
            using (device)
            {
                var services = await Request<GattDeviceServicesResult>(
                    device.GetGattServicesAsync(BluetoothCacheMode.Uncached), token, 12000);
                Check(services.Status, "Could not discover Bluetooth services");
                try
                {
                    var service = services.Services.FirstOrDefault(item => item.Uuid == RideProtocol.CurrentService) ??
                        services.Services.FirstOrDefault(item => item.Uuid == RideProtocol.LegacyService);
                    if (service == null) throw new InvalidOperationException("Could not find the Zwift Ride service.");
                    await Session(device, service, token);
                }
                finally { foreach (var service in services.Services) service.Dispose(); }
            }
        }

        private async Task Session(BluetoothLEDevice device, GattDeviceService service, CancellationToken token)
        {
            var characteristics = await Request<GattCharacteristicsResult>(
                service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached), token, 8000);
            Check(characteristics.Status, "Could not discover the button data stream");
            var data = characteristics.Characteristics.FirstOrDefault(item => item.Uuid == RideProtocol.Characteristic(2));
            var write = characteristics.Characteristics.FirstOrDefault(item => item.Uuid == RideProtocol.Characteristic(3));
            var reply = characteristics.Characteristics.FirstOrDefault(item => item.Uuid == RideProtocol.Characteristic(4));
            if (data == null || write == null || reply == null)
                throw new InvalidOperationException("The Bluetooth service is missing a required characteristic.");

            var alive = System.Diagnostics.Stopwatch.StartNew();
            bool currentMap = service.Uuid == RideProtocol.CurrentService;
            long lastPacket = 0;
            var firstPacket = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var disconnected = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            bool announced = false;
            int closed = 0;
            Windows.Foundation.TypedEventHandler<BluetoothLEDevice, object> connectionChanged = (sender, args) =>
            {
                if (sender.ConnectionStatus == BluetoothConnectionStatus.Disconnected) disconnected.TrySetResult(true);
            };
            Windows.Foundation.TypedEventHandler<GattCharacteristic, GattValueChangedEventArgs> notification = (sender, args) =>
            {
                if (Volatile.Read(ref closed) != 0) return;
                using (var reader = DataReader.FromBuffer(args.CharacteristicValue))
                {
                    var packet = new byte[reader.UnconsumedBufferLength];
                    reader.ReadBytes(packet);
                    RideState state;
                    if (RideProtocol.Parse(packet, currentMap, out state))
                    {
                        Interlocked.Exchange(ref lastPacket, alive.ElapsedMilliseconds);
                        firstPacket.TrySetResult(true);
                        Input(state);
                    }
                    else if (packet.Length > 0 && (packet[0] == 0x15 || packet[0] == 0x19))
                    {
                        Interlocked.Exchange(ref lastPacket, alive.ElapsedMilliseconds);
                        firstPacket.TrySetResult(true);
                    }
                }
            };
            Windows.Foundation.TypedEventHandler<GattCharacteristic, GattValueChangedEventArgs> response = (sender, args) => { };
            device.ConnectionStatusChanged += connectionChanged;
            data.ValueChanged += notification;
            reply.ValueChanged += response;
            try
            {
                await Subscribe(data, token);
                await Subscribe(reply, token);
                using (var writer = new DataWriter())
                {
                    writer.WriteBytes(Encoding.ASCII.GetBytes("RideOn"));
                    var option = (write.CharacteristicProperties & GattCharacteristicProperties.WriteWithoutResponse) != 0
                        ? GattWriteOption.WriteWithoutResponse : GattWriteOption.WriteWithResponse;
                    Check(await Request<GattCommunicationStatus>(write.WriteValueAsync(writer.DetachBuffer(), option), token, 6500),
                        "Could not start the controller");
                }
                var ready = await Task.WhenAny(firstPacket.Task, disconnected.Task, Task.Delay(7500, token));
                token.ThrowIfCancellationRequested();
                if (ready != firstPacket.Task)
                    throw new InvalidOperationException("The controller is not responding. Close Zwift and press a Ride button.");
                announced = true;
                Link(true);
                Status("Connected · both sides via the left controller");
                while (!token.IsCancellationRequested && !disconnected.Task.IsCompleted)
                {
                    if (alive.ElapsedMilliseconds - Interlocked.Read(ref lastPacket) > 4500) break;
                    await Task.WhenAny(disconnected.Task, Task.Delay(300, token));
                }
            }
            finally
            {
                Interlocked.Exchange(ref closed, 1);
                if (announced) Link(false);
                device.ConnectionStatusChanged -= connectionChanged;
                data.ValueChanged -= notification;
                reply.ValueChanged -= response;
            }
        }

        private static async Task Subscribe(GattCharacteristic characteristic, CancellationToken token)
        {
            var mode = (characteristic.CharacteristicProperties & GattCharacteristicProperties.Notify) != 0
                ? GattClientCharacteristicConfigurationDescriptorValue.Notify : GattClientCharacteristicConfigurationDescriptorValue.Indicate;
            var result = await Request<GattCommunicationStatus>(
                characteristic.WriteClientCharacteristicConfigurationDescriptorAsync(mode), token, 6500);
            Check(result, "Could not subscribe to controller notifications");
        }

        private static async Task<T> Request<T>(object operation, CancellationToken token, int timeout)
        {
            using (var time = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                time.CancelAfter(timeout);
                try
                {
                    var task = (Task<T>)AsTask.MakeGenericMethod(typeof(T)).Invoke(null, new[] { operation, (object)time.Token });
                    return await task.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    token.ThrowIfCancellationRequested();
                    throw new TimeoutException("The Bluetooth operation timed out.");
                }
            }
        }

        private static void Check(GattCommunicationStatus status, string operation)
        {
            if (status != GattCommunicationStatus.Success)
                throw new InvalidOperationException(operation + " (" + status + ").");
        }
    }
}
