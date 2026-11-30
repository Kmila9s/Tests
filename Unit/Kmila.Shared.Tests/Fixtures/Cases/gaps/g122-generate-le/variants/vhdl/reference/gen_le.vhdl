-- `if N <= 4 generate`: a condition, not an assignment to N (the Operation constructor took
-- the first `<=` as a signal assignment when the left side resolved).
library ieee;
use ieee.std_logic_1164.all;

entity gen_le is
  generic (N : integer := 3);
  port (y : out integer);
end entity;

architecture rtl of gen_le is
begin
  small : if N <= 4 generate
    y <= N * 100;
  end generate;
  big : if N > 4 generate
    y <= N;
  end generate;
end architecture;
