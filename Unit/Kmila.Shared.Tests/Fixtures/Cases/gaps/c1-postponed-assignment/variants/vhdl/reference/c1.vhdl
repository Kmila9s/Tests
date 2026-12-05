library ieee; use ieee.std_logic_1164.all; use ieee.numeric_std.all;
entity c1 is end;
architecture a of c1 is
  signal d, y : std_logic := '0';
begin
  postponed y <= d;
  process begin wait for 1 ns; d <= '1'; wait; end process;
end;
