using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace SpireWatch.Mod;

internal sealed class ViewerProcess(string executable) : IDisposable
{
    private Process? _child;
    private readonly ConcurrentQueue<(ulong Request, string? Address)> _addresses = new();

    internal bool IsRunning => _child is { HasExited: false };

    internal bool Show(string? sharedAddress = null)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                if (_child is null || _child.HasExited)
                {
                    _child?.Dispose();
                    var launch = new ProcessStartInfo(executable)
                    {
                        WorkingDirectory = Path.GetDirectoryName(executable)!,
                        UseShellExecute = false,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true,
                    };
                    launch.ArgumentList.Add("--game-pid");
                    launch.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    _child = Process.Start(launch);
                    if (_child is not null)
                    {
                        _child.OutputDataReceived += (_, e) => ReceiveAddress(e.Data);
                        _child.BeginOutputReadLine();
                    }
                }
                if (_child is not null)
                {
                    _child.StandardInput.WriteLine(sharedAddress is null ? "show" : $"watch-page {sharedAddress}");
                    _child.StandardInput.Flush();
                    ModEntry.Log(sharedAddress is null ? "Viewer requested." : "Viewer requested for shared page.");
                    return true;
                }
            }
            catch (IOException)
            {
                _child?.Dispose();
                _child = null;
            }
            catch (Win32Exception exception)
            {
                ModEntry.Log($"Viewer launch failed: {exception.Message}");
                return false;
            }
            catch (InvalidOperationException exception)
            {
                ModEntry.Log($"Viewer launch failed: {exception.Message}");
                return false;
            }
        }
        return false;
    }

    internal bool RequestAddress(ulong request)
    {
        if (!IsRunning)
        {
            return false;
        }
        try
        {
            _child!.StandardInput.WriteLine($"get-page {request.ToString(CultureInfo.InvariantCulture)}");
            _child.StandardInput.Flush();
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    internal bool TryReadAddress(out (ulong Request, string? Address) address) => _addresses.TryDequeue(out address);

    private void ReceiveAddress(string? line)
    {
        if (line?.StartsWith("page ", StringComparison.Ordinal) != true)
        {
            return;
        }
        var fields = line.Split(' ', 3);
        if (fields.Length == 3 && ulong.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var request))
        {
            _addresses.Enqueue((request, fields[2]));
        }
    }

    internal void StopShared()
    {
        if (_child is null || _child.HasExited)
        {
            return;
        }
        try
        {
            _child.StandardInput.WriteLine("stop-room");
            _child.StandardInput.Flush();
        }
        catch (IOException) { }
    }

    public void Dispose()
    {
        if (_child is null)
        {
            return;
        }
        try
        {
            if (!_child.HasExited)
            {
                _child.StandardInput.WriteLine("close");
            }
            _child.StandardInput.Dispose();
        }
        catch (IOException) { }
        finally
        {
            _child.Dispose();
        }
    }
}
