namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    // A source of WoW icon files, looked up by the icon's file ID (the number
    // the addon saves for each slot). Returns the raw BLP file, or null when the
    // source does not have that icon. Throws on transient failures (network,
    // busy files) so the cache can try again later.
    //
    // Providers today: WagoIconProvider (wago.tools). A local game-file (CASC)
    // provider can be added behind the same interface.
    internal interface IIconProvider
    {
        String Name { get; }

        Boolean Enabled { get; }

        Task<Byte[]> GetBlpAsync(Int64 fileId, CancellationToken cancel);
    }
}
