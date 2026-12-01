/*
The MIT License (MIT)

Copyright (c) 2007 - 2021 Microting A/S

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
*/
namespace eFormAPI.Web.Infrastructure.Models.Settings.Admin;

public class LoginPageSettingsModel
{
    public string MainText { get; set; }
    public bool MainTextVisible { get; set; }
    public string SecondaryText { get; set; }
    public bool SecondaryTextVisible { get; set; }
    public string ImageLink { get; set; }
    public bool ImageLinkVisible { get; set; }
    public bool IsSMTPExists { get; set; }
    public bool IsSendGridExists { get; set; }

    /// <summary>Show "Log ind med my.microting.com": Identity:Mode is Shadow or Central.</summary>
    public bool CentralLogin { get; set; }

    /// <summary>Identity:Mode is Central: my.microting.com sends a linked user's reset mail, so
    /// the forgot-password link shows even without the tenant's own SendGrid.</summary>
    public bool CentralMode { get; set; }

    /// <summary>Send the login page straight to my.microting.com: Mode Central and Identity:WebRedirect on.</summary>
    public bool WebRedirect { get; set; }
}