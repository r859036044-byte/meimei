@tool
extends Node
class_name MCPWebSocketServer

signal command_received(id: String, command: String, params: Dictionary)
signal client_connected()
signal client_disconnected()

const DEFAULT_PORT := 6550
const STALE_CONNECTION_TIMEOUT_MSEC := 45000
const CLOSE_CODE_STALE := 4002
const CLOSE_REASON_STALE := "Connection timed out (no activity)"

var _server: TCPServer
# Multi-client support: each entry is:
# { "ws": WebSocketPeer, "tcp": StreamPeerTCP, "connected": bool, "host": String, "port": int, "last_activity_msec": int }
var _clients: Array = []
# Maps request id -> client entry so responses always route back to the caller.
var _request_owners: Dictionary = {}
var _connected_host: String = ""
var _connected_port: int = 0


func _process(_delta: float) -> void:
	if not _server:
		return

	while _server.is_connection_available():
		_accept_connection()

	if not _clients.is_empty():
		_process_clients()


func start_server(port: int = DEFAULT_PORT, bind_address: String = "127.0.0.1") -> Error:
	_server = TCPServer.new()
	var err := _server.listen(port, bind_address)
	if err != OK:
		_server = null
		MCPLog.error("Failed to start server on %s:%d: %s" % [bind_address, port, error_string(err)])
		return err

	return OK


func stop_server() -> void:
	for client in _clients:
		var ws: WebSocketPeer = client.get("ws")
		if ws:
			ws.close()
		var tcp: StreamPeerTCP = client.get("tcp")
		if tcp:
			tcp.disconnect_from_host()
	_clients.clear()
	_request_owners.clear()

	if _server:
		_server.stop()
		_server = null

	_connected_host = ""
	_connected_port = 0


func get_connected_host() -> String:
	return _connected_host


func get_connected_port() -> int:
	return _connected_port


func send_response(response: Dictionary) -> void:
	var json := JSON.stringify(response)
	var id := str(response.get("id", ""))

	if not id.is_empty() and _request_owners.has(id):
		var owner: Dictionary = _request_owners[id]
		_request_owners.erase(id)
		var owner_ws: WebSocketPeer = owner.get("ws")
		if owner_ws and owner_ws.get_ready_state() == WebSocketPeer.STATE_OPEN:
			owner_ws.send_text(json)
			return

	# Fallback: send to the first open client if no specific owner was recorded.
	for client in _clients:
		var ws: WebSocketPeer = client.get("ws")
		if ws and ws.get_ready_state() == WebSocketPeer.STATE_OPEN:
			ws.send_text(json)
			return

	MCPLog.warn("Cannot send response: not connected")


func _accept_connection() -> void:
	var incoming := _server.take_connection()
	if not incoming:
		return

	var ws := WebSocketPeer.new()
	ws.outbound_buffer_size = 16 * 1024 * 1024  # 16MB for screenshot data
	var err := ws.accept_stream(incoming)
	if err != OK:
		MCPLog.error("Failed to accept WebSocket stream: %s" % error_string(err))
		incoming.disconnect_from_host()
		return

	var host := incoming.get_connected_host()
	var port := incoming.get_connected_port()
	var client := {
		"ws": ws,
		"tcp": incoming,
		"connected": false,
		"host": host,
		"port": port,
		"last_activity_msec": Time.get_ticks_msec(),
	}
	_clients.append(client)
	_connected_host = host
	_connected_port = port

	MCPLog.info("TCP connection received from %s:%d (total clients: %d)" % [host, port, _clients.size()])


func _process_clients() -> void:
	var keep: Array = []
	var now := Time.get_ticks_msec()

	for client in _clients:
		var ws: WebSocketPeer = client["ws"]
		ws.poll()
		var state := ws.get_ready_state()

		match state:
			WebSocketPeer.STATE_CONNECTING:
				keep.append(client)

			WebSocketPeer.STATE_OPEN:
				if not client["connected"]:
					client["connected"] = true
					client["last_activity_msec"] = now
					_connected_host = client["host"]
					_connected_port = client["port"]
					client_connected.emit()
					MCPLog.info("WebSocket handshake complete (%s:%d)" % [client["host"], client["port"]])

				var tcp: StreamPeerTCP = client["tcp"]
				if tcp and tcp.get_status() != StreamPeerTCP.STATUS_CONNECTED:
					MCPLog.warn("Closing stale connection (TCP peer disconnected)")
					ws.close(CLOSE_CODE_STALE, CLOSE_REASON_STALE)
					keep.append(client)
					continue
				if now - int(client["last_activity_msec"]) > STALE_CONNECTION_TIMEOUT_MSEC:
					MCPLog.warn("Closing stale connection (no activity for %ds)" % (STALE_CONNECTION_TIMEOUT_MSEC / 1000))
					ws.close(CLOSE_CODE_STALE, CLOSE_REASON_STALE)
					keep.append(client)
					continue

				while ws.get_available_packet_count() > 0:
					client["last_activity_msec"] = now
					var packet := ws.get_packet()
					_handle_packet(client, packet)

				keep.append(client)

			WebSocketPeer.STATE_CLOSING:
				keep.append(client)

			WebSocketPeer.STATE_CLOSED:
				_cleanup_client(client)

	_clients = keep
	if _clients.is_empty():
		_connected_host = ""
		_connected_port = 0


func _cleanup_client(client: Dictionary) -> void:
	var tcp: StreamPeerTCP = client.get("tcp")
	if tcp:
		tcp.disconnect_from_host()
	# Remove any pending request owner mappings for this client.
	var stale_ids: Array = []
	for req_id in _request_owners.keys():
		if _request_owners[req_id] == client:
			stale_ids.append(req_id)
	for req_id in stale_ids:
		_request_owners.erase(req_id)

	if client.get("connected", false):
		client["connected"] = false
		# Only emit client_disconnected if no other open clients remain.
		var any_other := false
		for other in _clients:
			if other != client and other.get("connected", false):
				any_other = true
				break
		if not any_other:
			client_disconnected.emit()


func _handle_packet(client: Dictionary, packet: PackedByteArray) -> void:
	var text := packet.get_string_from_utf8()

	var json := JSON.new()
	var err := json.parse(text)
	if err != OK:
		MCPLog.error("Failed to parse command: %s" % json.get_error_message())
		_send_error_response(client, "", "PARSE_ERROR", "Invalid JSON: %s" % json.get_error_message())
		return

	if not json.data is Dictionary:
		MCPLog.error("Invalid command format: expected JSON object")
		_send_error_response(client, "", "INVALID_FORMAT", "Expected JSON object")
		return

	var data: Dictionary = json.data
	if not data.has("id") or not data.has("command"):
		MCPLog.error("Invalid command format")
		_send_error_response(client, str(data.get("id", "")), "INVALID_FORMAT", "Missing 'id' or 'command' field")
		return

	var id: String = str(data.get("id"))
	var command: String = data.get("command")
	var params: Dictionary = data.get("params", {})

	if not id.is_empty():
		_request_owners[id] = client

	command_received.emit(id, command, params)


func _send_error_response(client: Dictionary, id: String, code: String, message: String) -> void:
	var ws: WebSocketPeer = client.get("ws")
	if not ws or ws.get_ready_state() != WebSocketPeer.STATE_OPEN:
		return
	ws.send_text(JSON.stringify({
		"id": id,
		"status": "error",
		"error": {
			"code": code,
			"message": message
		}
	}))
