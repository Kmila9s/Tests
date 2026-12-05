-- A function parameter of a package subtype (word is unsigned(WIDTH - 1 downto 0), word8 is unsigned(7 downto 0)):
-- unsigned arithmetic in the body (found while preparing the generic packages of C24b).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
package lp is
  constant WIDTH : natural := 8;
  constant A1 : natural := 2 ** WIDTH - 1;
  constant A2 : natural := WIDTH * 2;
  constant A3 : natural := 2 ** 8 - 1;
  subtype word is unsigned(WIDTH - 1 downto 0);
  subtype word8 is unsigned(7 downto 0);
  function inc(v : word) return word;
  function inc8(v : word8) return word8;
end package;
package body lp is
  function inc(v : word) return word is begin return v + 3; end function;
  function inc8(v : word8) return word8 is begin return v + 3; end function;
end package body;
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.lp.all;
entity subtype_params is
end entity;
architecture sim of subtype_params is
  signal a1, a2, a3, n, n8 : natural := 0;
  signal w : word := (others => '0');
begin
  a1 <= A1; a2 <= A2; a3 <= A3;
  process
  begin
    wait for 1 ns;
    n8 <= to_integer(inc8(x"05"));
    n <= to_integer(inc(x"05"));
    w <= inc(w);
    wait;
  end process;
end architecture;
