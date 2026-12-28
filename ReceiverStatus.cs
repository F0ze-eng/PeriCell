namespace PeriCell
{
    internal static class ReceiverStatus
    {
        // An attached receiver is useful for diagnosis but does not identify
        // an active wireless device. All readers share one anonymous hint.
        internal const string NoReading="接收器未返回外设电量，请唤醒设备后刷新。";
    }
}
