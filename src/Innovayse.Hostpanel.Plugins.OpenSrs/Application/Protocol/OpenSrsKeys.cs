namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>The names of the items and attributes of the OpenSRS XML API that the plugin writes or reads.</summary>
internal static class OpenSrsKeys
{
    /// <summary>The item that names the protocol of a command.</summary>
    public const string Protocol = "protocol";

    /// <summary>The protocol every command speaks.</summary>
    public const string ProtocolName = "XCP";

    /// <summary>The item that names the command.</summary>
    public const string Action = "action";

    /// <summary>The item that names the object a command acts on.</summary>
    public const string TargetObject = "object";

    /// <summary>The item that holds the attributes of a command or of an answer.</summary>
    public const string Attributes = "attributes";

    /// <summary>The item of an answer that tells whether the command succeeded.</summary>
    public const string IsSuccess = "is_success";

    /// <summary>The item of an answer that holds the response code.</summary>
    public const string ResponseCode = "response_code";

    /// <summary>The value of a flag that is on.</summary>
    public const string FlagOn = "1";

    /// <summary>The value of a flag that is off.</summary>
    public const string FlagOff = "0";

    /// <summary>The domain a command acts on.</summary>
    public const string Domain = "domain";

    /// <summary>The kind of data a <c>get</c> command reads.</summary>
    public const string Type = "type";

    /// <summary>The kind of data a <c>modify</c> command changes.</summary>
    public const string Data = "data";

    /// <summary>The kind of order a registration places.</summary>
    public const string RegType = "reg_type";

    /// <summary>The registration type of a new registration.</summary>
    public const string RegTypeNew = "new";

    /// <summary>The registration type of a transfer in.</summary>
    public const string RegTypeTransfer = "transfer";

    /// <summary>The user name of the registrant profile an order creates.</summary>
    public const string RegUsername = "reg_username";

    /// <summary>The password of the registrant profile an order creates.</summary>
    public const string RegPassword = "reg_password";

    /// <summary>The registration period in years.</summary>
    public const string Period = "period";

    /// <summary>How OpenSRS processes an order.</summary>
    public const string Handle = "handle";

    /// <summary>The value of <see cref="Handle"/> that carries the order out at once.</summary>
    public const string HandleProcess = "process";

    /// <summary>The automatic renewal flag.</summary>
    public const string AutoRenew = "auto_renew";

    /// <summary>The flag that lets a domain expire silently.</summary>
    public const string LetExpire = "let_expire";

    /// <summary>The flag that switches WHOIS privacy on for a registration.</summary>
    public const string WhoisPrivacyFlag = "f_whois_privacy";

    /// <summary>The flag that says the order names its own nameservers.</summary>
    public const string CustomNameservers = "custom_nameservers";

    /// <summary>The flag that says the order names its own technical contact.</summary>
    public const string CustomTechContact = "custom_tech_contact";

    /// <summary>The flag that says a transfer in names its own nameservers.</summary>
    public const string CustomTransferNameservers = "custom_transfer_nameservers";

    /// <summary>The flag that applies the contacts of a transfer in when it completes.</summary>
    public const string ChangeContact = "change_contact";

    /// <summary>The authorization code of a transfer in.</summary>
    public const string AuthInfo = "auth_info";

    /// <summary>The collection of contacts of a domain.</summary>
    public const string ContactSet = "contact_set";

    /// <summary>The contact of the owner, the registrant.</summary>
    public const string ContactOwner = "owner";

    /// <summary>The administrative contact.</summary>
    public const string ContactAdmin = "admin";

    /// <summary>The billing contact.</summary>
    public const string ContactBilling = "billing";

    /// <summary>The technical contact.</summary>
    public const string ContactTech = "tech";

    /// <summary>The first name of a contact.</summary>
    public const string FirstName = "first_name";

    /// <summary>The last name of a contact.</summary>
    public const string LastName = "last_name";

    /// <summary>The organization of a contact.</summary>
    public const string OrganizationName = "org_name";

    /// <summary>The first address line of a contact.</summary>
    public const string Address1 = "address1";

    /// <summary>The second address line of a contact.</summary>
    public const string Address2 = "address2";

    /// <summary>The third address line of a contact.</summary>
    public const string Address3 = "address3";

    /// <summary>The city of a contact.</summary>
    public const string City = "city";

    /// <summary>The state of a contact, and the state of the WHOIS privacy service in its answer.</summary>
    public const string State = "state";

    /// <summary>The postal code of a contact.</summary>
    public const string PostalCode = "postal_code";

    /// <summary>The country of a contact.</summary>
    public const string Country = "country";

    /// <summary>The phone number of a contact.</summary>
    public const string Phone = "phone";

    /// <summary>The e-mail address of a contact.</summary>
    public const string Email = "email";

    /// <summary>The list of nameservers of a domain.</summary>
    public const string NameserverList = "nameserver_list";

    /// <summary>The name of a nameserver.</summary>
    public const string NameserverName = "name";

    /// <summary>The position of a nameserver in a command.</summary>
    public const string NameserverSortOrder = "sortorder";

    /// <summary>The position of a nameserver in an answer.</summary>
    public const string NameserverSortOrderReply = "sort_order";

    /// <summary>The expiry year the renewal command names.</summary>
    public const string CurrentExpirationYear = "currentexpirationyear";

    /// <summary>The flag that says a change applies to every domain of the profile.</summary>
    public const string AffectDomains = "affect_domains";

    /// <summary>The lock state of a domain.</summary>
    public const string LockState = "lock_state";

    /// <summary>The kind of nameserver operation.</summary>
    public const string OperationType = "op_type";

    /// <summary>The value of <see cref="OperationType"/> that replaces the whole list.</summary>
    public const string OperationAssign = "assign";

    /// <summary>The nameservers a replacement assigns.</summary>
    public const string AssignNameservers = "assign_ns";

    /// <summary>The flag that asks a transfer check for the state of the transfer.</summary>
    public const string CheckStatus = "check_status";

    /// <summary>The reseller a transfer cancel names.</summary>
    public const string Reseller = "reseller";

    /// <summary>The answer item that says whether the domain is held under the reseller profile.</summary>
    public const string SponsoringReseller = "sponsoring_rsp";

    /// <summary>The answer item that holds the expiry date of a domain.</summary>
    public const string ExpireDate = "expiredate";

    /// <summary>The answer item that holds the authorization code of a domain.</summary>
    public const string DomainAuthInfo = "domain_auth_info";

    /// <summary>The answer item that says whether the top level domain supports locking.</summary>
    public const string DomainSupports = "domain_supports";

    /// <summary>The answer item that says whether the lock can be changed now.</summary>
    public const string CanModify = "can_modify";

    /// <summary>The answer item that holds the status of a lookup, of a transfer or of an order.</summary>
    public const string Status = "status";

    /// <summary>The answer item that tells why a lookup answer is special.</summary>
    public const string Reason = "reason";

    /// <summary>The answer item that says a transfer check could transfer the domain.</summary>
    public const string Transferable = "transferrable";

    /// <summary>The answer item that says the supplier of a top level domain is unavailable.</summary>
    public const string NoService = "noservice";

    /// <summary>The answer item that says an order was forced into the pending queue.</summary>
    public const string ForcedPending = "forced_pending";

    /// <summary>The answer item that says an order is processed asynchronously.</summary>
    public const string AsyncReason = "async_reason";

    /// <summary>The answer item that holds the orders of a domain.</summary>
    public const string Orders = "orders";

    /// <summary>The answer item that holds the new expiry of a renewed domain.</summary>
    public const string RegistrationExpirationDate = "registration expiration date";

    /// <summary>The answer item that holds the outcome per domain of a modification.</summary>
    public const string Details = "details";

    /// <summary>The item that holds the records of a DNS zone, in a command and in an answer.</summary>
    public const string Records = "records";

    /// <summary>The answer item that says whether the domain uses the nameservers of the OpenSRS DNS service.</summary>
    public const string NameserversOk = "nameservers_ok";

    /// <summary>The name of a record inside the zone: empty for the zone itself.</summary>
    public const string Subdomain = "subdomain";

    /// <summary>The address of an A record.</summary>
    public const string IpAddress = "ip_address";

    /// <summary>The address of an AAAA record.</summary>
    public const string Ipv6Address = "ipv6_address";

    /// <summary>The target name of a CNAME, MX or SRV record.</summary>
    public const string Hostname = "hostname";

    /// <summary>The content of a TXT record.</summary>
    public const string Text = "text";

    /// <summary>The priority of an MX or SRV record.</summary>
    public const string Priority = "priority";

    /// <summary>The weight of an SRV record.</summary>
    public const string Weight = "weight";

    /// <summary>The port of an SRV record.</summary>
    public const string Port = "port";

    /// <summary>The type name of the records of an address, the key of the list that holds them in a zone.</summary>
    public const string RecordA = "A";

    /// <summary>The type name of the records of an IPv6 address.</summary>
    public const string RecordAaaa = "AAAA";

    /// <summary>The type name of the records of an alias.</summary>
    public const string RecordCname = "CNAME";

    /// <summary>The type name of the records of a mail exchanger.</summary>
    public const string RecordMx = "MX";

    /// <summary>The type name of the records of a service locator.</summary>
    public const string RecordSrv = "SRV";

    /// <summary>The type name of the records of a text.</summary>
    public const string RecordTxt = "TXT";

    /// <summary>The first day of the range of expiry dates a listing asks for.</summary>
    public const string ExpireFrom = "exp_from";

    /// <summary>The last day of the range of expiry dates a listing asks for.</summary>
    public const string ExpireTo = "exp_to";

    /// <summary>The number of the page of a listing, in a command and in an answer.</summary>
    public const string Page = "page";

    /// <summary>The most items a page of a listing holds.</summary>
    public const string PageLimit = "limit";

    /// <summary>The item of an answer that holds the domains of a page of the listing by expiry date.</summary>
    public const string ExpiringDomains = "exp_domains";

    /// <summary>The name of a domain in a listing by expiry date.</summary>
    public const string ListedName = "name";

    /// <summary>The expiry date of a domain in a listing by expiry date, written <c>yyyy-MM-dd</c>.</summary>
    public const string ListedExpireDate = "expiredate";

    /// <summary>The item of an answer that is <c>1</c> when more pages of the listing follow.</summary>
    public const string Remainder = "remainder";

    /// <summary>The word, name or phrase a name suggestion starts from.</summary>
    public const string SearchString = "searchstring";

    /// <summary>The kinds of answer a name suggestion is asked for.</summary>
    public const string Services = "services";

    /// <summary>The kind of name suggestion that proposes similar names.</summary>
    public const string ServiceSuggestion = "suggestion";

    /// <summary>The top level domains a name suggestion is asked for, each with its leading dot.</summary>
    public const string Tlds = "tlds";

    /// <summary>The item that overrides the defaults of a kind of name suggestion.</summary>
    public const string ServiceOverride = "service_override";

    /// <summary>The most names a kind of name suggestion answers.</summary>
    public const string Maximum = "maximum";

    /// <summary>The list of names a kind of name suggestion answers.</summary>
    public const string Items = "items";
}
