-- v3.3.2 D (H1, from KmilaHardware espnow_burst): a unit with a signal named x instantiates one that writes x"A5".
library ieee; use ieee.std_logic_1164.all;
entity h1_leaf is port (y : out std_logic_vector(7 downto 0)); end;
architecture a of h1_leaf is
  signal s : std_logic_vector(7 downto 0) := x"A5";
begin
  y <= s;
end;
library ieee; use ieee.std_logic_1164.all;
entity h1_mid is port (z : out std_logic_vector(7 downto 0)); end;
architecture a of h1_mid is
  signal x : std_logic_vector(7 downto 0);
begin
  u : entity work.h1_leaf port map (y => x);
  z <= x;
end;
library ieee; use ieee.std_logic_1164.all;
entity h1_bitstring_prefix is end;
architecture a of h1_bitstring_prefix is
  signal z : std_logic_vector(7 downto 0);
begin
  dut : entity work.h1_mid port map (z => z);
end;
