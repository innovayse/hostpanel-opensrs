namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>An order in the model of the fake OpenSRS, as <c>get_orders_by_domain</c> lists it.</summary>
/// <param name="Type">The kind of order, for example <c>new</c> or <c>transfer</c>.</param>
/// <param name="Status">The status of the order, for example <c>pending</c> or <c>cancelled</c>.</param>
/// <param name="HoldsName">
/// Whether the order takes the name while it waits, so a lookup answers that a registration waits. An order forced into
/// the pending queue does not take it.
/// </param>
internal sealed record FakeOrder(string Type, string Status, bool HoldsName);
