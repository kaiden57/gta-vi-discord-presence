-- Writes the player's position to location.json in this folder every few seconds.
-- The desktop app reads it. This mod only reads from the game and has no network access.
local function finite(v)
  return type(v) == "number" and v > -math.huge and v < math.huge
end

local function sample()
  local ped = vh.native("PLAYER::PLAYER_PED_ID")
  if not ped or vh.native("ENTITY::DOES_ENTITY_EXIST", ped) ~= true then return end
  local p = vh.native("ENTITY::GET_ENTITY_COORDS", ped, true)
  if type(p) ~= "table" or not finite(p.x) or not finite(p.y) then return end
  vh.write_file("location.json", vh.json.encode({x = p.x, y = p.y}))
end

local reported = false
vh.every(5000, function()
  local ok, err = pcall(sample)
  if not ok and not reported then
    reported = true
    vh.log("could not write the location: " .. tostring(err))
  end
end)
