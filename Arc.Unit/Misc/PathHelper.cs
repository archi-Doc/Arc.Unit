// Copyright (c) All contributors. All rights reserved. Licensed under the MIT license.

using System.Runtime.CompilerServices;

namespace Arc.Unit;

/// <summary>
/// Helper methods for paths, files and directories.
/// </summary>
/// <remarks>
/// The <c>Try*</c> methods return a failure value instead of throwing when an I/O operation fails.
/// </remarks>
public static class PathHelper
{
    /// <summary>
    /// Appends bytes to a file. The file is created if it does not exist, but its directory is not.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <param name="bytes">The bytes to append.</param>
    /// <param name="cancellationToken">The token which cancels the operation.</param>
    /// <returns><see langword="true"/> if all the bytes were appended; <see langword="false"/> if the operation failed or was canceled while writing.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> had already been canceled.</exception>
    /// <remarks>
    /// If the write fails, the original length of the file is restored where possible, so the same bytes can be appended again.
    /// </remarks>
    public static Task<bool> TryAppendAllBytesAsync(string path, byte[] bytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        return TryAppendAllBytesAsync(path, bytes.AsMemory(), cancellationToken);
    }

    /// <summary>
    /// Appends bytes to a file. The file is created if it does not exist, but its directory is not.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <param name="bytes">The bytes to append. The memory is not copied, so do not change it until the task completes.</param>
    /// <param name="cancellationToken">The token which cancels the operation.</param>
    /// <returns><see langword="true"/> if all the bytes were appended; <see langword="false"/> if the operation failed or was canceled while writing.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> had already been canceled.</exception>
    /// <remarks>
    /// If the write fails, the original length of the file is restored where possible, so the same bytes can be appended again.
    /// </remarks>
    public static async Task<bool> TryAppendAllBytesAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using var fileHandle = File.OpenHandle(path, FileMode.Append, FileAccess.Write, FileShare.Read, FileOptions.Asynchronous);
            var fileOffset = RandomAccess.GetLength(fileHandle);
            try
            {
                await RandomAccess.WriteAsync(fileHandle, bytes, fileOffset, cancellationToken).ConfigureAwait(false);
            }
            catch
            {// Remove the bytes which were written before the failure (e.g. the disk is full).
                RandomAccess.SetLength(fileHandle, fileOffset);
                throw;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Combines a directory path with a base directory, unless it is rooted. The result is the same as that of <see cref="GetRootedDirectory(string, string)"/>.
    /// </summary>
    /// <param name="baseDirectory">The base directory.</param>
    /// <param name="directory">The directory, which may be relative to <paramref name="baseDirectory"/>.</param>
    /// <returns><paramref name="directory"/> if it is rooted, <paramref name="baseDirectory"/> if <paramref name="directory"/> is empty, or the combined path.</returns>
    public static string CombineDirectory(string baseDirectory, string directory)
    {
        if (string.IsNullOrEmpty(directory))
        {
            return baseDirectory;
        }
        else if (Path.IsPathRooted(directory))
        {// Contains a root.
            return directory;
        }
        else
        {
            return Path.Combine(baseDirectory, directory);
        }
    }

    /// <summary>
    /// Creates a directory and its parent directories. Nothing happens if the directory already exists.
    /// </summary>
    /// <param name="directory">The directory path.</param>
    /// <returns>The directory, or <see langword="null"/> if it could not be created.</returns>
    public static DirectoryInfo? TryCreateDirectory(string directory)
    {
        try
        {
            return Directory.CreateDirectory(directory);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Deletes a file.
    /// </summary>
    /// <param name="file">The file path.</param>
    /// <returns><see langword="true"/> if the file was deleted or did not exist; <see langword="false"/> if it could not be deleted, or its directory does not exist.</returns>
    public static bool TryDeleteFile(string file)
    {
        try
        {
            File.Delete(file);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Deletes a directory with all its files and subdirectories.
    /// </summary>
    /// <param name="directory">The directory path.</param>
    /// <returns><see langword="true"/> if the directory was deleted; <see langword="false"/> if it could not be deleted completely, or did not exist.</returns>
    public static bool TryDeleteDirectory(string directory)
    {
        try
        {
            Directory.Delete(directory, true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Combines a directory path with a base directory, unless it is rooted.
    /// </summary>
    /// <param name="baseDirectory">The base directory.</param>
    /// <param name="directory">The directory, which may be relative to <paramref name="baseDirectory"/>.</param>
    /// <returns><paramref name="directory"/> if it is rooted; otherwise, the combined path.</returns>
    public static string GetRootedDirectory(string baseDirectory, string directory)
        => GetRootedFile(baseDirectory, directory);

    /// <summary>
    /// Combines a file path with a base directory, unless it is rooted.
    /// </summary>
    /// <param name="baseDirectory">The base directory.</param>
    /// <param name="file">The file path, which may be relative to <paramref name="baseDirectory"/>.</param>
    /// <returns><paramref name="file"/> if it is rooted; otherwise, the combined path.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string GetRootedFile(string baseDirectory, string file)
    {
        if (Path.IsPathRooted(file))
        {
            return file;
        }
        else
        {
            return Path.Combine(baseDirectory, file);
        }
    }

    /// <summary>
    /// Gets a value indicating whether the process runs in a container. The environment variable <c>DOTNET_RUNNING_IN_CONTAINER</c> and the file <c>/.dockerenv</c> are checked once.
    /// </summary>
    public static bool IsRunningInContainer { get; } = GetRunningInContainer();

    internal static bool GetRunningInContainer()
    {
        if (string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return File.Exists("/.dockerenv");
    }
}
