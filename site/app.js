// The "Call a method, see the request" demo, and the copy button.
(() => {
  const base = "https://api.example.com/v1";

  // Each call: what the caller writes, the request EasyPeasy sends, and what the caller gets back.
  // Path and query values are marked [like this] so they can be highlighted.
  const calls = {
    get: {
      call: "GetAsync(42)",
      verb: "GET",
      path: "/customers/[42]",
      headers: [["Accept", "application/json"]],
      status: "200 OK",
      result: 'Customer { Id = 42, Name = "Ann" }',
    },
    search: {
      call: 'SearchAsync("ann", ["vip", "uk"])',
      verb: "GET",
      path: "/customers?name=[ann]&tag=[vip]&tag=[uk]",
      headers: [["Accept", "application/json"]],
      status: "200 OK",
      result: 'List<Customer> [\n  Customer { Id = 42, Name = "Ann" },\n  Customer { Id = 77, Name = "Annika" }\n]',
    },
    create: {
      call: 'CreateAsync(new Customer(0, "Bob"))',
      verb: "POST",
      path: "/customers",
      headers: [
        ["Accept", "application/json"],
        ["Content-Type", "application/json; charset=utf-8"],
      ],
      body: '{"id":0,"name":"Bob"}',
      status: "201 Created",
      result: 'Customer { Id = 108, Name = "Bob" }',
    },
    delete: {
      call: 'DeleteAsync(42, "\\"v7\\"")',
      verb: "DELETE",
      path: "/customers/[42]",
      headers: [
        ["Accept", "application/json"],
        ["If-Match", '"v7"'],
      ],
      status: "204 No Content",
      result: "Task completes. A 4xx or 5xx would throw ApiException\nwith the status code and the response body.",
    },
    tryget: {
      call: "TryGetAsync(404)",
      verb: "GET",
      path: "/customers/[404]",
      headers: [["Accept", "application/json"]],
      status: "404 Not Found",
      bad: true,
      result: "ApiResponse<Customer> {\n  IsSuccessStatusCode = false,\n  StatusCode = NotFound,\n  Content = null,\n  Error = ApiException (body included)\n}\nNothing is thrown: you check the status.",
    },
    export: {
      call: "ExportAsync()",
      verb: "GET",
      path: "/customers/export",
      headers: [["Accept", "application/json"]],
      status: "200 OK, streaming",
      result: 'await foreach (var customer in customers.ExportAsync())\n\n// Each Customer is yielded as soon as it is read,\n// while the rest of the JSON array is still arriving.',
    },
  };

  const $ = (id) => document.getElementById(id);
  const callText = $("call-text");
  const requestLine = $("request-line");
  const requestHeaders = $("request-headers");
  const requestBody = $("request-body");
  const responseStatus = $("response-status");
  const responseResult = $("response-result");
  const buttons = document.querySelectorAll(".call");

  function el(tag, className, text) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined) node.textContent = text;
    return node;
  }

  // Splits "/customers/[42]" into plain and highlighted pieces.
  function pathPieces(path) {
    const pieces = [];
    const pattern = /\[([^\]]*)\]/g;
    let last = 0;
    let match;
    while ((match = pattern.exec(path)) !== null) {
      if (match.index > last) pieces.push(el("span", "url-path", path.slice(last, match.index)));
      pieces.push(el("span", "url-value", match[1]));
      last = match.index + match[0].length;
    }
    if (last < path.length) pieces.push(el("span", "url-path", path.slice(last)));
    return pieces;
  }

  function assemble(container, children) {
    container.replaceChildren(...children);
    children.forEach((child, index) => child.style.setProperty("--i", String(index)));
    container.classList.remove("assemble");
    void container.offsetWidth; // restart the animation
    container.classList.add("assemble");
  }

  function show(key) {
    const call = calls[key];
    if (!call) return;

    buttons.forEach((button) => button.setAttribute("aria-pressed", String(button.dataset.call === key)));

    callText.textContent = call.call;

    assemble(requestLine, [
      el("span", "verb", call.verb),
      el("span", "url-base", base),
      ...pathPieces(call.path),
    ]);

    const headerNodes = [];
    for (const [name, value] of call.headers) {
      headerNodes.push(el("dt", "", name + ":"), el("dd", "", value));
    }
    assemble(requestHeaders, headerNodes);

    requestBody.hidden = !call.body;
    requestBody.textContent = call.body || "";

    responseStatus.textContent = call.status;
    responseStatus.classList.toggle("bad", Boolean(call.bad));
    responseResult.textContent = call.result;
  }

  buttons.forEach((button) => button.addEventListener("click", () => show(button.dataset.call)));
  show("get");

  // Copy buttons
  document.querySelectorAll(".copy").forEach((button) => {
    button.addEventListener("click", async () => {
      const text = document.getElementById(button.dataset.copy)?.textContent ?? "";
      try {
        await navigator.clipboard.writeText(text);
        button.textContent = "Copied";
      } catch {
        button.textContent = "Select and copy";
      }
      setTimeout(() => (button.textContent = "Copy"), 1800);
    });
  });
})();
